using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PulperiaBarrio.Data;
using PulperiaBarrio.Models;

namespace PulperiaBarrio.Controllers;

public class ReservasController(PulperiaBarrioContext context) : Controller
{
    private static readonly TimeSpan CostaRicaOffset = TimeSpan.FromHours(-6);

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var modelo = new ReservaFormularioViewModel();
        await CargarFormularioAsync(modelo);
        return View(modelo);
    }

    [HttpGet]
    public async Task<IActionResult> ProductosPorSucursal(int sucursalId)
    {
        var productos = await context.ProductosInventario.AsNoTracking()
            .Where(producto => producto.SucursalId == sucursalId)
            .OrderBy(producto => producto.Producto)
            .Select(producto => new
            {
                productoId = producto.ProductoId,
                nombre = producto.Producto,
                categoria = producto.Categoria,
                disponible = producto.CantidadDisponible,
                maximoPorCliente = producto.MaxCantidadReserva,
                horasReserva = producto.MaxHorasReserva
            })
            .ToListAsync();

        return Json(productos);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(ReservaFormularioViewModel modelo)
    {
        if (!ModelState.IsValid)
        {
            await CargarFormularioAsync(modelo);
            return View("Index", modelo);
        }

        var reserva = new Reserva
        {
            ClienteId = modelo.ClienteId!.Value,
            SucursalId = modelo.SucursalId!.Value,
            ProductoId = modelo.ProductoId!.Value,
            Cantidad = modelo.Cantidad,
            FechaVencimiento = DateTimeOffset.UtcNow,
            Estado = "RESERVADO"
        };
        context.Reservas.Add(reserva);

        try
        {
            await context.SaveChangesAsync();
        }
        catch (Exception exception) when (PostgresExceptionHelper.Find(exception) is not null)
        {
            ViewData["ErrorTrigger"] = PostgresExceptionHelper.Find(exception)!.MessageText;
            await CargarFormularioAsync(modelo);
            return View("Index", modelo);
        }

        var creada = await context.Reservas.AsNoTracking()
            .SingleAsync(item => item.Id == reserva.Id);
        var detalleCreada = await context.ReservasClientes.AsNoTracking()
            .SingleAsync(item => item.ReservaId == creada.Id);
        var vencimientoLocal = creada.FechaVencimiento.ToOffset(CostaRicaOffset);
        TempData["Mensaje"] = $"Reserva #{creada.Id}: {detalleCreada.Cliente}, {creada.Cantidad} × {detalleCreada.Producto} en {detalleCreada.Sucursal}.";
        TempData["Vencimiento"] = vencimientoLocal.ToString(
            "dd/MM/yyyy HH:mm",
            CultureInfo.GetCultureInfo("es-CR"));
        return RedirectToAction(nameof(Index));
    }

    private async Task CargarFormularioAsync(ReservaFormularioViewModel modelo)
    {
        modelo.Clientes = await context.Clientes.AsNoTracking()
            .OrderBy(cliente => cliente.Nombre)
            .Select(cliente => new SelectListItem
            {
                Value = cliente.Id.ToString(CultureInfo.InvariantCulture),
                Text = cliente.Nombre,
                Selected = cliente.Id == modelo.ClienteId
            })
            .ToListAsync();

        modelo.Sucursales = await context.Sucursales.AsNoTracking()
            .OrderBy(sucursal => sucursal.Nombre)
            .Select(sucursal => new SelectListItem
            {
                Value = sucursal.Id.ToString(CultureInfo.InvariantCulture),
                Text = sucursal.Nombre,
                Selected = sucursal.Id == modelo.SucursalId
            })
            .ToListAsync();

        if (modelo.SucursalId is null)
        {
            modelo.Productos = [];
            return;
        }

        modelo.Productos = await context.ProductosInventario.AsNoTracking()
            .Where(producto => producto.SucursalId == modelo.SucursalId.Value)
            .OrderBy(producto => producto.Producto)
            .Select(producto => new SelectListItem
            {
                Value = producto.ProductoId.ToString(CultureInfo.InvariantCulture),
                Text = $"{producto.Producto} — Disponible: {producto.CantidadDisponible} | Máximo por cliente: {producto.MaxCantidadReserva} | Reserva: {producto.MaxHorasReserva} h",
                Selected = producto.ProductoId == modelo.ProductoId
            })
            .ToListAsync();
    }
}
