using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PulperiaBarrio.Data;
using PulperiaBarrio.Models;
using PulperiaBarrio.Services;

namespace PulperiaBarrio.Controllers;

public class CancelacionController(
    PulperiaBarrioContext context,
    EstadoCancelacion estadoCancelacion) : Controller
{
    private static readonly TimeSpan CostaRicaOffset = TimeSpan.FromHours(-6);
    private static readonly CultureInfo CulturaCostaRica = CultureInfo.GetCultureInfo("es-CR");

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await CrearModeloAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Estado()
    {
        var modelo = await CrearModeloAsync();
        return Json(new
        {
            ultimaEjecucion = modelo.UltimaEjecucion?
                .ToOffset(CostaRicaOffset)
                .ToString("dd/MM/yyyy HH:mm:ss", CulturaCostaRica),
            cantidadCancelada = modelo.CantidadCancelada,
            totalAcumulado = modelo.TotalAcumulado,
            clientesPenalizados = modelo.ClientesPenalizados.Select(cliente => new
            {
                nombre = cliente.Nombre,
                baneadoHasta = cliente.BaneadoHasta.ToString("dd/MM/yyyy HH:mm", CulturaCostaRica)
            })
        });
    }

    private async Task<CancelacionViewModel> CrearModeloAsync()
    {
        var estado = estadoCancelacion.ObtenerEstado();
        var ahora = DateTime.UtcNow;
        var clientes = await context.Clientes.AsNoTracking()
            .Where(cliente => cliente.BaneadoHasta != null && cliente.BaneadoHasta > ahora)
            .OrderBy(cliente => cliente.Nombre)
            .Select(cliente => new
            {
                cliente.Nombre,
                BaneadoHasta = cliente.BaneadoHasta!.Value
            })
            .ToListAsync();

        return new CancelacionViewModel
        {
            UltimaEjecucion = estado.UltimaEjecucion,
            CantidadCancelada = estado.CantidadCancelada,
            TotalAcumulado = estado.TotalAcumulado,
            ClientesPenalizados = clientes.Select(cliente => new ClientePenalizadoViewModel
            {
                Nombre = cliente.Nombre,
                BaneadoHasta = new DateTimeOffset(
                    DateTime.SpecifyKind(cliente.BaneadoHasta, DateTimeKind.Utc))
                    .ToOffset(CostaRicaOffset)
            }).ToList()
        };
    }
}
