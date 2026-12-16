namespace PulperiaBarrio.Models;

public class ClienteReservasViewModel
{
    public string NombreCliente { get; set; } = string.Empty;

    public IReadOnlyList<ReservaClienteDetalleViewModel> Reservas { get; set; } = [];
}

public class ReservaClienteDetalleViewModel
{
    public string Producto { get; set; } = string.Empty;

    public string Sucursal { get; set; } = string.Empty;

    public int Cantidad { get; set; }

    public DateTimeOffset FechaReserva { get; set; }

    public DateTimeOffset FechaVencimiento { get; set; }

    public string Resultado { get; set; } = string.Empty;
}

public class ArticuloConsultaViewModel
{
    public int ProductoId { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public string Categoria { get; set; } = string.Empty;

    public decimal Precio { get; set; }

    public string? Atributos { get; set; }

    public IReadOnlyList<ExistenciaSucursalViewModel> Existencias { get; set; } = [];
}

public class ExistenciaSucursalViewModel
{
    public int SucursalId { get; set; }

    public string NombreSucursal { get; set; } = string.Empty;

    public string Estado { get; set; } = string.Empty;

    public int CantidadDisponible { get; set; }

    public long CantidadReservada { get; set; }
}

public class SucursalConsultaViewModel
{
    public int SucursalId { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public string Ubicacion { get; set; } = string.Empty;

    public bool Activa { get; set; }

    public string Estado { get; set; } = string.Empty;
}

public class SucursalDetalleViewModel
{
    public int SucursalId { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public string Ubicacion { get; set; } = string.Empty;

    public bool Activa { get; set; }

    public string Estado { get; set; } = string.Empty;

    public bool NoDisponible { get; set; }

    public IReadOnlyList<ProductoSucursalDetalleViewModel> Productos { get; set; } = [];
}

public class ProductoSucursalDetalleViewModel
{
    public int ProductoId { get; set; }

    public string Producto { get; set; } = string.Empty;

    public string Categoria { get; set; } = string.Empty;

    public int Disponible { get; set; }

    public long Reservada { get; set; }

    public int ExistenciaMinima { get; set; }
}

public class ReservasProductoSucursalViewModel
{
    public int SucursalId { get; set; }

    public int ProductoId { get; set; }

    public string Producto { get; set; } = string.Empty;

    public string EstadoSucursal { get; set; } = string.Empty;

    public bool NoDisponible { get; set; }

    public IReadOnlyList<ReservaProductoSucursalViewModel> Reservas { get; set; } = [];
}

public class ReservaProductoSucursalViewModel
{
    public string Cliente { get; set; } = string.Empty;

    public int Cantidad { get; set; }

    public DateTimeOffset FechaReserva { get; set; }

    public DateTimeOffset FechaVencimiento { get; set; }

    public string Estado { get; set; } = string.Empty;
}

public class SimulacionSucursalViewModel
{
    public int SucursalId { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public string Estado { get; set; } = string.Empty;

    public bool SimularCaida { get; set; }
}
