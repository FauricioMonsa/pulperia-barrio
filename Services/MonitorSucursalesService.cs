using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Polly.CircuitBreaker;
using PulperiaBarrio.Data;

namespace PulperiaBarrio.Services;

public sealed class MonitorSucursalesService(
    IServiceScopeFactory scopeFactory,
    CircuitosSucursalesService circuitos,
    IOptions<CircuitoOptions> options,
    ILogger<MonitorSucursalesService> logger) : BackgroundService
{
    private readonly TimeSpan _intervalo = TimeSpan.FromSeconds(
        options.Value.IntervaloMonitoreoSegundos);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_intervalo);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await VerificarSucursalesAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "No se pudieron monitorear las sucursales.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task VerificarSucursalesAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<PulperiaBarrioContext>();
        var sucursales = await context.Sucursales.AsNoTracking()
            .Select(sucursal => new SucursalInformacion(
                sucursal.Id,
                sucursal.Nombre,
                sucursal.Ubicacion,
                sucursal.Activa))
            .ToListAsync(cancellationToken);
        circuitos.SincronizarSucursales(sucursales);

        foreach (var sucursal in sucursales)
        {
            var sucursalId = sucursal.Id;
            try
            {
                await circuitos.ObtenerPipeline(sucursalId).ExecuteAsync(async token =>
                {
                    if (circuitos.EstaSimulandoCaida(sucursalId))
                    {
                        throw new InvalidOperationException(
                            $"La sucursal {sucursalId} está marcada como caída.");
                    }

                    if (!await context.Database.CanConnectAsync(token))
                    {
                        throw new InvalidOperationException(
                            "No fue posible establecer conexión con la base de datos.");
                    }
                }, cancellationToken);
            }
            catch (BrokenCircuitException)
            {
                logger.LogDebug("El circuito de la sucursal {SucursalId} permanece abierto.", sucursalId);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "Falló la prueba de conexión de la sucursal {SucursalId}.",
                    sucursalId);
            }
        }
    }
}
