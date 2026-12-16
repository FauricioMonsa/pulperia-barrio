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

    [HttpGet]
    public async Task<IActionResult> DetalleSucursal(int id)
    {
        var modelo = await CargarDetalleSucursalAsync(id);
        return modelo is null ? NotFound() : View(modelo);
    }

    [HttpGet]
    public async Task<IActionResult> ContenidoDetalleSucursal(int id)
    {
        var modelo = await CargarDetalleSucursalAsync(id);
        return modelo is null
            ? NotFound()
            : PartialView("_ContenidoDetalleSucursal", modelo);
    }

    [HttpGet]
    public async Task<IActionResult> ReservasPorProducto(int sucursalId, int productoId)
    {
        var estado = circuitos.ObtenerEstado(sucursalId);
        if (estado != CircuitosSucursalesService.Cerrado)
        {
            return PartialView("_ReservasProductoSucursal", new ReservasProductoSucursalViewModel
            {
                SucursalId = sucursalId,
                ProductoId = productoId,
                EstadoSucursal = estado,
                NoDisponible = true
            });
        }

        var producto = await context.ProductosInventario.AsNoTracking()
            .Where(item => item.SucursalId == sucursalId && item.ProductoId == productoId)
            .Select(item => item.Producto)
            .SingleOrDefaultAsync();
        if (producto is null)
        {
            return NotFound();
        }

        estado = circuitos.ObtenerEstado(sucursalId);
        if (estado != CircuitosSucursalesService.Cerrado)
        {
            return PartialView("_ReservasProductoSucursal", new ReservasProductoSucursalViewModel
            {
                SucursalId = sucursalId,
                ProductoId = productoId,
                Producto = producto,
                EstadoSucursal = estado,
                NoDisponible = true
            });
        }

        var reservas = await (
            from detalle in context.ReservasClientes.AsNoTracking()
            join reserva in context.Reservas.AsNoTracking()
                on detalle.ReservaId equals reserva.Id
            where reserva.SucursalId == sucursalId && reserva.ProductoId == productoId
            orderby detalle.FechaReserva descending, detalle.ReservaId descending
            select new ReservaProductoSucursalViewModel
            {
                Cliente = detalle.Cliente,
                Cantidad = detalle.Cantidad,
                FechaReserva = new DateTimeOffset(
                    DateTime.SpecifyKind(detalle.FechaReserva, DateTimeKind.Utc)).ToOffset(CostaRicaOffset),
                FechaVencimiento = new DateTimeOffset(
                    DateTime.SpecifyKind(detalle.FechaVencimiento, DateTimeKind.Utc)).ToOffset(CostaRicaOffset),
                Estado = detalle.Resultado
            })
            .ToListAsync();

        estado = circuitos.ObtenerEstado(sucursalId);
        return PartialView("_ReservasProductoSucursal", new ReservasProductoSucursalViewModel
        {
            SucursalId = sucursalId,
            ProductoId = productoId,
            Producto = producto,
            EstadoSucursal = estado,
            NoDisponible = estado != CircuitosSucursalesService.Cerrado,
            Reservas = estado == CircuitosSucursalesService.Cerrado ? reservas : []
        });
    }

    private async Task<SucursalDetalleViewModel?> CargarDetalleSucursalAsync(int sucursalId)
    {
        var estado = circuitos.ObtenerEstado(sucursalId);
        if (estado != CircuitosSucursalesService.Cerrado)
        {
            var informacion = circuitos.ObtenerInformacionSucursales([sucursalId]).SingleOrDefault();
            return informacion is null
                ? null
                : new SucursalDetalleViewModel
                {
                    SucursalId = informacion.Id,
                    Nombre = informacion.Nombre,
                    Ubicacion = informacion.Ubicacion,
                    Activa = informacion.Activa,
                    Estado = estado,
                    NoDisponible = true
                };
        }

        var sucursal = await context.Sucursales.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == sucursalId);
        if (sucursal is null)
        {
            return null;
        }

        estado = circuitos.ObtenerEstado(sucursalId);
        if (estado != CircuitosSucursalesService.Cerrado)
        {
            return CrearDetalleSucursal(sucursal.Id, sucursal.Nombre, sucursal.Ubicacion, sucursal.Activa, estado);
        }

        var productos = await context.ProductosInventario.AsNoTracking()
            .Where(item => item.SucursalId == sucursalId)
            .OrderBy(item => item.Producto)
            .Select(item => new ProductoSucursalDetalleViewModel
            {
                ProductoId = item.ProductoId,
                Producto = item.Producto,
                Categoria = item.Categoria,
                Disponible = item.CantidadDisponible,
                Reservada = item.CantidadReservada,
                ExistenciaMinima = item.ExistenciaMinima
            })
            .ToListAsync();

        estado = circuitos.ObtenerEstado(sucursalId);
        return estado == CircuitosSucursalesService.Cerrado
            ? CrearDetalleSucursal(sucursal.Id, sucursal.Nombre, sucursal.Ubicacion, sucursal.Activa, estado, productos)
            : CrearDetalleSucursal(sucursal.Id, sucursal.Nombre, sucursal.Ubicacion, sucursal.Activa, estado);
    }

    private static SucursalDetalleViewModel CrearDetalleSucursal(
        int sucursalId,
        string nombre,
        string ubicacion,
        bool activa,
        string estado,
        IReadOnlyList<ProductoSucursalDetalleViewModel>? productos = null)
    {
        return new SucursalDetalleViewModel
        {
            SucursalId = sucursalId,
            Nombre = nombre,
            Ubicacion = ubicacion,
            Activa = activa,
            Estado = estado,
            NoDisponible = estado != CircuitosSucursalesService.Cerrado,
            Productos = productos ?? []
        };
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
