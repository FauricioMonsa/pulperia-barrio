namespace PulperiaBarrio.Services;

public sealed class CircuitoOptions
{
    public int FallosParaAbrir { get; set; } = 3;

    public int DuracionAperturaSegundos { get; set; } = 30;

    public int IntervaloMonitoreoSegundos { get; set; } = 5;
}

public sealed record SucursalInformacion(
    int Id,
    string Nombre,
    string Ubicacion,
    bool Activa);
