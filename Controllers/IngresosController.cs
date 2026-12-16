using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PulperiaBarrio.Data;
using PulperiaBarrio.Models;
using PulperiaBarrio.Services;

namespace PulperiaBarrio.Controllers;

public class IngresosController(
    PulperiaBarrioContext context,
    CircuitosSucursalesService circuitos) : Controller
{
    private static readonly TimeSpan CostaRicaOffset = TimeSpan.FromHours(-6);

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var modelo = new IngresoInventarioFormularioViewModel();
        await CargarFormularioAsync(modelo);
        return View(modelo);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Registrar(IngresoInventarioFormularioViewModel modelo)
    {
        if (modelo.SucursalId is not null &&
            circuitos.ObtenerEstado(modelo.SucursalId.Value) != CircuitosSucursalesService.Cerrado)
        {
            ModelState.AddModelError(nameof(modelo.SucursalId), "La sucursal está temporalmente fuera de servicio.");
        }

        if (!ModelState.IsValid)
        {
            await CargarFormularioAsync(modelo);
            return View("Index", modelo);
        }

        var ingreso = new IngresoInventario
        {
            SucursalId = modelo.SucursalId!.Value,
            ProductoId = modelo.ProductoId!.Value,
            Cantidad = modelo.Cantidad
        };
        context.IngresosInventario.Add(ingreso);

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

        var disponible = await context.ProductosInventario.AsNoTracking()
            .Where(item => item.SucursalId == ingreso.SucursalId && item.ProductoId == ingreso.ProductoId)
            .Select(item => item.CantidadDisponible)
            .SingleAsync();

        TempData["Mensaje"] = "El ingreso se registró correctamente.";
        TempData["DisponibleActual"] = disponible.ToString(CultureInfo.InvariantCulture);
        return RedirectToAction(nameof(Index));
    }

    private async Task CargarFormularioAsync(IngresoInventarioFormularioViewModel modelo)
    {
        var sucursalesAbiertas = circuitos.ObtenerSucursalesNoDisponibles();
        modelo.Sucursales = await context.Sucursales.AsNoTracking()
            .Where(sucursal => !sucursalesAbiertas.Contains(sucursal.Id))
            .OrderBy(sucursal => sucursal.Nombre)
            .Select(sucursal => new SelectListItem
            {
                Value = sucursal.Id.ToString(CultureInfo.InvariantCulture),
                Text = sucursal.Nombre,
                Selected = sucursal.Id == modelo.SucursalId
            })
            .ToListAsync();

        modelo.Productos = await context.Productos.AsNoTracking()
            .OrderBy(producto => producto.Nombre)
            .Select(producto => new SelectListItem
            {
                Value = producto.Id.ToString(CultureInfo.InvariantCulture),
                Text = producto.Nombre,
                Selected = producto.Id == modelo.ProductoId
            })
            .ToListAsync();

        modelo.UltimosIngresos = await (
            from ingreso in context.IngresosInventario.AsNoTracking()
            join sucursal in context.Sucursales.AsNoTracking() on ingreso.SucursalId equals sucursal.Id
            join producto in context.Productos.AsNoTracking() on ingreso.ProductoId equals producto.Id
            join inventario in context.ProductosInventario.AsNoTracking()
                on new { ingreso.SucursalId, ProductoId = ingreso.ProductoId }
                equals new { inventario.SucursalId, inventario.ProductoId }
            orderby ingreso.Fecha descending, ingreso.Id descending
            select new IngresoInventarioListaItemViewModel
            {
                Id = ingreso.Id,
                Sucursal = sucursal.Nombre,
                Producto = producto.Nombre,
                Cantidad = ingreso.Cantidad,
                Fecha = ingreso.Fecha,
                DisponibleActual = inventario.CantidadDisponible
            })
            .Take(20)
            .ToListAsync();
    }
}
