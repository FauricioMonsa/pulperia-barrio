using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using Polly;
using Polly.CircuitBreaker;
using PulperiaBarrio.Hubs;

namespace PulperiaBarrio.Services;

public sealed class CircuitosSucursalesService
{
    public const string Cerrado = "CERRADO";
    public const string Abierto = "ABIERTO";
    public const string Semiabierto = "SEMIABIERTO";

    private readonly ConcurrentDictionary<int, CircuitoSucursal> _circuitos = new();
    private readonly ConcurrentDictionary<int, SucursalInformacion> _sucursales = new();
    private readonly IHubContext<SucursalesHub> _hubContext;
    private readonly CircuitoOptions _options;

    public CircuitosSucursalesService(
        IHubContext<SucursalesHub> hubContext,
        IOptions<CircuitoOptions> options)
    {
        _hubContext = hubContext;
        _options = options.Value;
        ValidarConfiguracion();
    }

    public void RegistrarSucursal(int sucursalId)
    {
        _ = ObtenerCircuito(sucursalId);
    }

    public ResiliencePipeline ObtenerPipeline(int sucursalId)
    {
        return ObtenerCircuito(sucursalId).Pipeline;
    }

    public string ObtenerEstado(int sucursalId)
    {
        return _circuitos.TryGetValue(sucursalId, out var circuito)
            ? circuito.Estado
            : Cerrado;
    }

    public void SincronizarSucursales(IEnumerable<SucursalInformacion> sucursales)
    {
        var informacion = sucursales.ToArray();
        foreach (var sucursal in informacion)
        {
            _sucursales[sucursal.Id] = sucursal;
            RegistrarSucursal(sucursal.Id);
        }

        var idsActivos = informacion.Select(sucursal => sucursal.Id).ToHashSet();
        foreach (var sucursalId in _sucursales.Keys)
        {
            if (!idsActivos.Contains(sucursalId))
            {
                _sucursales.TryRemove(sucursalId, out _);
                _circuitos.TryRemove(sucursalId, out _);
            }
        }
    }

    public IReadOnlyList<SucursalInformacion> ObtenerInformacionSucursales(IEnumerable<int> sucursalIds)
    {
        var informacion = new List<SucursalInformacion>();
        foreach (var sucursalId in sucursalIds.Distinct())
        {
            if (_sucursales.TryGetValue(sucursalId, out var sucursal))
            {
                informacion.Add(sucursal);
            }
        }

        return informacion;
    }

    public IReadOnlyList<SucursalInformacion> ObtenerTodasLasSucursales()
    {
        return _sucursales.Values
            .OrderBy(sucursal => sucursal.Nombre)
            .ToList();
    }

    public bool ExisteSucursal(int sucursalId)
    {
        return _sucursales.ContainsKey(sucursalId);
    }

    public int[] ObtenerSucursalesNoDisponibles()
    {
        return _circuitos
            .Where(item => item.Value.Estado != Cerrado)
            .Select(item => item.Key)
            .ToArray();
    }

    public bool EstaSimulandoCaida(int sucursalId)
    {
        return _circuitos.TryGetValue(sucursalId, out var circuito) && circuito.SimularCaida;
    }

    public void EstablecerSimulacionCaida(int sucursalId, bool simularCaida)
    {
        ObtenerCircuito(sucursalId).SimularCaida = simularCaida;
    }

    private CircuitoSucursal ObtenerCircuito(int sucursalId)
    {
        return _circuitos.GetOrAdd(sucursalId, CrearCircuito);
    }

    private CircuitoSucursal CrearCircuito(int sucursalId)
    {
        var circuito = new CircuitoSucursal();
        var periodoMuestreo = TimeSpan.FromSeconds(
            Math.Max(_options.IntervaloMonitoreoSegundos * _options.FallosParaAbrir, 1));

        circuito.Pipeline = new ResiliencePipelineBuilder()
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                FailureRatio = (double)_options.FallosParaAbrir / (_options.FallosParaAbrir + 1d),
                MinimumThroughput = _options.FallosParaAbrir,
                SamplingDuration = periodoMuestreo,
                BreakDuration = TimeSpan.FromSeconds(_options.DuracionAperturaSegundos),
                OnOpened = _ => CambiarEstadoAsync(sucursalId, Abierto),
                OnClosed = _ => CambiarEstadoAsync(sucursalId, Cerrado),
                OnHalfOpened = _ => CambiarEstadoAsync(sucursalId, Semiabierto)
            })
            .Build();

        return circuito;
    }

    private async ValueTask CambiarEstadoAsync(int sucursalId, string estado)
    {
        if (_circuitos.TryGetValue(sucursalId, out var circuito))
        {
            circuito.Estado = estado;
        }

        await _hubContext.Clients.All.SendAsync(
            "EstadoSucursalCambiado",
            sucursalId,
            estado);
    }

    private void ValidarConfiguracion()
    {
        if (_options.FallosParaAbrir < 1 ||
            _options.DuracionAperturaSegundos < 1 ||
            _options.IntervaloMonitoreoSegundos < 1)
        {
            throw new InvalidOperationException(
                "La configuración Circuito requiere valores mayores que cero.");
        }
    }

    private sealed class CircuitoSucursal
    {
        public ResiliencePipeline Pipeline { get; set; } = ResiliencePipeline.Empty;

        public volatile string Estado = Cerrado;

        public volatile bool SimularCaida;
    }
}
