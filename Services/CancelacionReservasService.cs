using Microsoft.EntityFrameworkCore;
using PulperiaBarrio.Data;

namespace PulperiaBarrio.Services;

public sealed class CancelacionReservasService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly EstadoCancelacion _estado;
    private readonly ILogger<CancelacionReservasService> _logger;
    private readonly TimeSpan _intervalo;
    private readonly int _diasPenalizacion;
    private readonly int _minCanceladas;
    private readonly int _horasPenalizacion;

    public CancelacionReservasService(
        IServiceScopeFactory scopeFactory,
        EstadoCancelacion estado,
        IConfiguration configuration,
        ILogger<CancelacionReservasService> logger)
    {
        _scopeFactory = scopeFactory;
        _estado = estado;
        _logger = logger;
        _intervalo = TimeSpan.FromSeconds(
            LeerConfiguracionPositiva(configuration, "Reservas:IntervaloCancelacionSegundos", 60));
        _diasPenalizacion = LeerConfiguracionPositiva(configuration, "Reservas:DiasPenalizacion", 7);
        _minCanceladas = LeerConfiguracionPositiva(configuration, "Reservas:MinCanceladas", 3);
        _horasPenalizacion = LeerConfiguracionPositiva(configuration, "Reservas:HorasPenalizacion", 24);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_intervalo);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await EjecutarCicloAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task EjecutarCicloAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<PulperiaBarrioContext>();
            var cantidadCancelada = await context.Database
                .SqlQueryRaw<int>("SELECT fn_cancelar_reservas_vencidas() AS \"Value\"")
                .SingleAsync(stoppingToken);

            var fechaEjecucion = DateTimeOffset.UtcNow;
            _estado.RegistrarEjecucion(fechaEjecucion, cantidadCancelada);
            _logger.LogInformation(
                "Cancelación automática ejecutada: {CantidadCancelada} reserva(s) cancelada(s).",
                cantidadCancelada);

            var clientesPenalizados = await context.Database.ExecuteSqlInterpolatedAsync(
                $"""
                UPDATE cliente AS c
                SET baneado_hasta = now() + make_interval(hours => {_horasPenalizacion})
                WHERE (c.baneado_hasta IS NULL OR c.baneado_hasta <= now())
                  AND (
                    SELECT COUNT(*)
                    FROM reserva AS r
                    WHERE r.cliente_id = c.id
                      AND r.estado = 'CANCELADO'
                      AND r.fecha_reserva >= now() - make_interval(days => {_diasPenalizacion})
                  ) >= {_minCanceladas}
                  AND NOT EXISTS (
                    SELECT 1
                    FROM reserva AS r
                    WHERE r.cliente_id = c.id
                      AND r.estado = 'COMPRADO'
                      AND r.fecha_reserva >= now() - make_interval(days => {_diasPenalizacion})
                  )
                """,
                stoppingToken);

            if (clientesPenalizados > 0)
            {
                _logger.LogInformation(
                    "Penalización automática aplicada a {CantidadClientes} cliente(s).",
                    clientesPenalizados);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Falló el ciclo de cancelación automática de reservas.");
        }
    }

    private static int LeerConfiguracionPositiva(
        IConfiguration configuration,
        string clave,
        int valorPredeterminado)
    {
        var valor = configuration.GetValue<int?>(clave) ?? valorPredeterminado;
        if (valor <= 0)
        {
            throw new InvalidOperationException(
                $"La configuración {clave} debe ser un entero mayor que cero.");
        }

        return valor;
    }
}
