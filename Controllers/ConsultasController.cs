using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PulperiaBarrio.Data;
using PulperiaBarrio.Models;
using PulperiaBarrio.Services;

namespace PulperiaBarrio.Controllers;

public class ConsultasController(
    PulperiaBarrioContext context,
    CircuitosSucursalesService circuitos) : Controller
{
    private static readonly TimeSpan CostaRicaOffset = TimeSpan.FromHours(-6);

    [HttpGet]
    public async Task<IActionResult> Clientes(string? busqueda)
    {
        var clientes = context.Clientes.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            clientes = clientes.Where(cliente =>
                EF.Functions.ILike(cliente.Nombre, $"%{busqueda}%"));
        }

        ViewData["Busqueda"] = busqueda;
        return View(await clientes.OrderBy(cliente => cliente.Nombre).ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> DetalleReservas(int clienteId)
    {
        var cliente = await context.Clientes.AsNoTracking()
            .Where(item => item.Id == clienteId)
            .Select(item => item.Nombre)
            .SingleOrDefaultAsync();
        if (cliente is null)
        {
            return NotFound();
        }

        var reservas = await context.ReservasClientes.AsNoTracking()
            .Where(reserva => reserva.ClienteId == clienteId)
            .OrderByDescending(reserva => reserva.FechaReserva)
            .Select(reserva => new ReservaClienteDetalleViewModel
            {
                Producto = reserva.Producto,
                Sucursal = reserva.Sucursal,
                Cantidad = reserva.Cantidad,
                FechaReserva = new DateTimeOffset(
                    DateTime.SpecifyKind(reserva.FechaReserva, DateTimeKind.Utc)).ToOffset(CostaRicaOffset),
                FechaVencimiento = new DateTimeOffset(
                    DateTime.SpecifyKind(reserva.FechaVencimiento, DateTimeKind.Utc)).ToOffset(CostaRicaOffset),
                Resultado = reserva.Resultado
            })
            .ToListAsync();

        return PartialView("_DetalleReservas", new ClienteReservasViewModel
        {
            NombreCliente = cliente,
            Reservas = reservas
        });
    }

    [HttpGet]
    public async Task<IActionResult> Articulos(string? busqueda)
    {
        var modelo = await CargarArticulosAsync(busqueda);
        ConfigurarFormatoColones(busqueda);
        return View(modelo);
    }

    [HttpGet]
    public async Task<IActionResult> ContenidoArticulos(string? busqueda)
    {
        var modelo = await CargarArticulosAsync(busqueda);
        ConfigurarFormatoColones(busqueda);
        return PartialView("_ArticulosContenido", modelo);
    }

    [HttpGet]
    public async Task<IActionResult> Sucursales()
    {
        return View(await CargarSucursalesAsync());
    }

    [HttpGet]
    public async Task<IActionResult> ContenidoSucursales()
    {
        return PartialView("_FilasSucursales", await CargarSucursalesAsync());
    }

    private async Task<List<ArticuloConsultaViewModel>> CargarArticulosAsync(string? busqueda)
    {
        var sucursalesNoDisponibles = circuitos.ObtenerSucursalesNoDisponibles();
        var sucursalesFueraDeLinea = circuitos.ObtenerInformacionSucursales(sucursalesNoDisponibles)
            .OrderBy(sucursal => sucursal.Nombre)
            .ToList();

        var articulos = context.ProductosInventario.AsNoTracking();
        articulos = articulos.Where(producto => !sucursalesNoDisponibles.Contains(producto.SucursalId));
        if (!string.IsNullOrWhiteSpace(busqueda))
        {
            articulos = articulos.Where(producto =>
                EF.Functions.ILike(producto.Producto, $"%{busqueda}%"));
        }

        var filas = await articulos
            .OrderBy(producto => producto.Producto)
            .ThenBy(producto => producto.Sucursal)
            .ToListAsync();
        var modelo = filas
            .GroupBy(producto => producto.ProductoId)
            .Select(grupo =>
            {
                var producto = grupo.First();
                return new ArticuloConsultaViewModel
                {
                    ProductoId = producto.ProductoId,
                    Nombre = producto.Producto,
                    Categoria = producto.Categoria,
                    Precio = producto.Precio,
                    Atributos = producto.Atributos,
                    Existencias = grupo.Select(fila => new ExistenciaSucursalViewModel
                    {
                        NombreSucursal = fila.Sucursal,
                        SucursalId = fila.SucursalId,
                        Estado = circuitos.ObtenerEstado(fila.SucursalId),
                        CantidadDisponible = fila.CantidadDisponible,
                        CantidadReservada = fila.CantidadReservada
                    })
                    .Concat(sucursalesFueraDeLinea.Select(sucursal => new ExistenciaSucursalViewModel
                    {
                        SucursalId = sucursal.Id,
                        NombreSucursal = sucursal.Nombre,
                        Estado = circuitos.ObtenerEstado(sucursal.Id)
                    }))
                    .OrderBy(existencia => existencia.NombreSucursal)
                    .ToList()
                };
            })
            .ToList();

        return modelo;
    }

    private async Task<List<SucursalConsultaViewModel>> CargarSucursalesAsync()
    {
        var sucursalesNoDisponibles = circuitos.ObtenerSucursalesNoDisponibles();
        var sucursalesDisponibles = await context.Sucursales.AsNoTracking()
            .Where(sucursal => !sucursalesNoDisponibles.Contains(sucursal.Id))
            .OrderBy(sucursal => sucursal.Nombre)
            .ToListAsync();
        var sucursalesFueraDeLinea = circuitos.ObtenerInformacionSucursales(sucursalesNoDisponibles);

        var filas = sucursalesDisponibles.Select(sucursal => new SucursalConsultaViewModel
        {
            SucursalId = sucursal.Id,
            Nombre = sucursal.Nombre,
            Ubicacion = sucursal.Ubicacion,
            Activa = sucursal.Activa,
            Estado = circuitos.ObtenerEstado(sucursal.Id)
        }).Concat(sucursalesFueraDeLinea.Select(sucursal => new SucursalConsultaViewModel
        {
            SucursalId = sucursal.Id,
            Nombre = sucursal.Nombre,
            Ubicacion = sucursal.Ubicacion,
            Activa = sucursal.Activa,
            Estado = circuitos.ObtenerEstado(sucursal.Id)
        }));

        return filas.OrderBy(sucursal => sucursal.Nombre).ToList();
    }

    private void ConfigurarFormatoColones(string? busqueda)
    {
        ViewData["Busqueda"] = busqueda;
        ViewData["SucursalesNoDisponibles"] = circuitos
            .ObtenerInformacionSucursales(circuitos.ObtenerSucursalesNoDisponibles())
            .OrderBy(sucursal => sucursal.Nombre)
            .ToList();
        ViewData["FormatoColones"] = new NumberFormatInfo
        {
            NumberGroupSeparator = " ",
            NumberDecimalSeparator = ",",
            NumberGroupSizes = [3]
        };
    }
}
