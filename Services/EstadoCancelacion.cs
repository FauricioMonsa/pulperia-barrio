namespace PulperiaBarrio.Services;

public sealed record EstadoCancelacionSnapshot(
    DateTimeOffset? UltimaEjecucion,
    int CantidadCancelada,
    long TotalAcumulado);

public sealed class EstadoCancelacion
{
    private readonly object _sync = new();
    private DateTimeOffset? _ultimaEjecucion;
    private int _cantidadCancelada;
    private long _totalAcumulado;

    public EstadoCancelacionSnapshot ObtenerEstado()
    {
        lock (_sync)
        {
            return new EstadoCancelacionSnapshot(
                _ultimaEjecucion,
                _cantidadCancelada,
                _totalAcumulado);
        }
    }

    public void RegistrarEjecucion(DateTimeOffset fecha, int cantidadCancelada)
    {
        lock (_sync)
        {
            _ultimaEjecucion = fecha;
            _cantidadCancelada = cantidadCancelada;
            _totalAcumulado += cantidadCancelada;
        }
    }
}
