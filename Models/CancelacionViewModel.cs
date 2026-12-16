namespace PulperiaBarrio.Models;

public class CancelacionViewModel
{
    public DateTimeOffset? UltimaEjecucion { get; set; }

    public int CantidadCancelada { get; set; }

    public long TotalAcumulado { get; set; }

    public IReadOnlyList<ClientePenalizadoViewModel> ClientesPenalizados { get; set; } = [];
}

public class ClientePenalizadoViewModel
{
    public string Nombre { get; set; } = string.Empty;

    public DateTimeOffset BaneadoHasta { get; set; }
}
