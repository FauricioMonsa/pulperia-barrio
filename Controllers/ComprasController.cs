using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using PulperiaBarrio.Data;
using PulperiaBarrio.Models;

namespace PulperiaBarrio.Controllers;

public class ComprasController(PulperiaBarrioContext context) : Controller
{
    private static readonly TimeSpan CostaRicaOffset = TimeSpan.FromHours(-6);

    [HttpGet]
    public async Task<IActionResult> Index(int? clienteId)
    {
        var modelo = new ComprasIndexViewModel
        {
            ClienteId = clienteId,
            Clientes = await context.Clientes.AsNoTracking()
                .OrderBy(cliente => cliente.Nombre)
                .Select(cliente => new SelectListItem
                {
                    Value = cliente.Id.ToString(CultureInfo.InvariantCulture),
                    Text = cliente.Nombre,
                    Selected = cliente.Id == clienteId
                })
                .ToListAsync()
        };

        if (clienteId is not null)
        {
            var ahora = DateTime.UtcNow;
            var reservas = await context.ReservasClientes.AsNoTracking()
                .Where(reserva =>
                    reserva.ClienteId == clienteId.Value &&
                    reserva.Resultado == "RESERVADO" &&
                    reserva.FechaVencimiento >= ahora)
                .OrderBy(reserva => reserva.FechaVencimiento)
                .ToListAsync();

            modelo.Reservas = reservas.Select(reserva => new CompraReservaViewModel
            {
                ReservaId = reserva.ReservaId,
                Producto = reserva.Producto,
                Sucursal = reserva.Sucursal,
                Cantidad = reserva.Cantidad,
                FechaVencimiento = new DateTimeOffset(
                    DateTime.SpecifyKind(reserva.FechaVencimiento, DateTimeKind.Utc))
                    .ToOffset(CostaRicaOffset)
            }).ToList();
        }

        return View(modelo);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Comprar(int reservaId)
    {
        var reserva = await context.Reservas.AsNoTracking()
            .Where(item => item.Id == reservaId)
            .Select(item => new { item.Estado, item.FechaVencimiento })
            .SingleOrDefaultAsync();

        if (reserva is null)
        {
            return NotFound(new { mensaje = "La reserva ya no existe." });
        }

        var ahora = DateTimeOffset.UtcNow;
        if (reserva.FechaVencimiento < ahora)
        {
            return Conflict(new { mensaje = "La reserva ya venció" });
        }

        if (reserva.Estado != "RESERVADO")
        {
            return Conflict(new { mensaje = "La reserva ya no está disponible para comprar." });
        }

        try
        {
            var actualizadas = await context.Reservas
                .Where(item =>
                    item.Id == reservaId &&
                    item.Estado == "RESERVADO" &&
                    item.FechaVencimiento >= ahora)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(item => item.Estado, "COMPRADO"));

            if (actualizadas == 1)
            {
                return Json(new { mensaje = "La reserva se marcó como comprada." });
            }
        }
        catch (Exception exception) when (PostgresExceptionHelper.Find(exception) is not null)
        {
            return Conflict(new { mensaje = PostgresExceptionHelper.Find(exception)!.MessageText });
        }

        var estadoActual = await context.Reservas.AsNoTracking()
            .Where(item => item.Id == reservaId)
            .Select(item => new { item.Estado, item.FechaVencimiento })
            .SingleOrDefaultAsync();

        if (estadoActual is null)
        {
            return NotFound(new { mensaje = "La reserva ya no existe." });
        }

        return estadoActual.FechaVencimiento < DateTimeOffset.UtcNow
            ? Conflict(new { mensaje = "La reserva ya venció" })
            : Conflict(new { mensaje = "La reserva ya no está disponible para comprar." });
    }
}
