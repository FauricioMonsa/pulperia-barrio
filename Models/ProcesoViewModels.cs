using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace PulperiaBarrio.Models;

public class IngresoInventarioFormularioViewModel
{
    [Required(ErrorMessage = "Selecciona una sucursal.")]
    public int? SucursalId { get; set; }

    [Required(ErrorMessage = "Selecciona un producto.")]
    public int? ProductoId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "La cantidad debe ser mayor que 0.")]
    public int Cantidad { get; set; } = 1;

    public IReadOnlyList<SelectListItem> Sucursales { get; set; } = [];

    public IReadOnlyList<SelectListItem> Productos { get; set; } = [];

    public IReadOnlyList<IngresoInventarioListaItemViewModel> UltimosIngresos { get; set; } = [];
}

public class IngresoInventarioListaItemViewModel
{
    public int Id { get; set; }

    public string Sucursal { get; set; } = string.Empty;

    public string Producto { get; set; } = string.Empty;

    public int Cantidad { get; set; }

    public DateTimeOffset Fecha { get; set; }

    public int DisponibleActual { get; set; }
}

public class ReservaFormularioViewModel
{
    [Required(ErrorMessage = "Selecciona un cliente.")]
    public int? ClienteId { get; set; }

    [Required(ErrorMessage = "Selecciona una sucursal.")]
    public int? SucursalId { get; set; }

    [Required(ErrorMessage = "Selecciona un producto.")]
    public int? ProductoId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "La cantidad debe ser mayor que 0.")]
    public int Cantidad { get; set; } = 1;

    public IReadOnlyList<SelectListItem> Clientes { get; set; } = [];

    public IReadOnlyList<SelectListItem> Sucursales { get; set; } = [];

    public IReadOnlyList<SelectListItem> Productos { get; set; } = [];
}

public class CompraReservaViewModel
{
    public int ReservaId { get; set; }

    public string Producto { get; set; } = string.Empty;

    public string Sucursal { get; set; } = string.Empty;

    public int Cantidad { get; set; }

    public DateTimeOffset FechaVencimiento { get; set; }
}

public class ComprasIndexViewModel
{
    public int? ClienteId { get; set; }

    public IReadOnlyList<SelectListItem> Clientes { get; set; } = [];

    public IReadOnlyList<CompraReservaViewModel> Reservas { get; set; } = [];
}
