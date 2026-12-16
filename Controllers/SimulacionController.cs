using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PulperiaBarrio.Data;
using PulperiaBarrio.Models;
using PulperiaBarrio.Services;

namespace PulperiaBarrio.Controllers;

public class SimulacionController(
    PulperiaBarrioContext context,
    CircuitosSucursalesService circuitos) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var sucursales = await ObtenerSucursalesAsync();
        return View(sucursales);
    }

    [HttpGet]
    public async Task<IActionResult> Estados()
    {
        var sucursales = await ObtenerInformacionAsync();
        return Json(sucursales.Select(sucursal => new
        {
            sucursalId = sucursal.Id,
            estado = circuitos.ObtenerEstado(sucursal.Id)
        }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CambiarSimulacion(int sucursalId, bool simularCaida)
    {
        if (!circuitos.ExisteSucursal(sucursalId))
        {
            return NotFound(new { mensaje = "La sucursal ya no existe." });
        }

        circuitos.EstablecerSimulacionCaida(sucursalId, simularCaida);
        return Json(new
        {
            sucursalId,
            simularCaida,
            estado = circuitos.ObtenerEstado(sucursalId)
        });
    }

    private async Task<List<SimulacionSucursalViewModel>> ObtenerSucursalesAsync()
    {
        var sucursales = await ObtenerInformacionAsync();
        return sucursales.Select(sucursal => new SimulacionSucursalViewModel
        {
            SucursalId = sucursal.Id,
            Nombre = sucursal.Nombre,
            Estado = circuitos.ObtenerEstado(sucursal.Id),
            SimularCaida = circuitos.EstaSimulandoCaida(sucursal.Id)
        }).ToList();
    }

    private async Task<IReadOnlyList<SucursalInformacion>> ObtenerInformacionAsync()
    {
        var sucursales = circuitos.ObtenerTodasLasSucursales();
        if (sucursales.Count > 0)
        {
            return sucursales;
        }

        sucursales = await context.Sucursales.AsNoTracking()
            .OrderBy(sucursal => sucursal.Nombre)
            .Select(sucursal => new SucursalInformacion(
                sucursal.Id,
                sucursal.Nombre,
                sucursal.Ubicacion,
                sucursal.Activa))
            .ToListAsync();
        circuitos.SincronizarSucursales(sucursales);
        return sucursales;
    }
}
