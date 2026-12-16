using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PulperiaBarrio.Models;

[Table("reserva")]
public class Reserva
{
    [Key]
    [Column("id")]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int Id { get; set; }

    [Column("cliente_id")]
    public int ClienteId { get; set; }

    [Column("sucursal_id")]
    public int SucursalId { get; set; }

    [Column("producto_id")]
    public int ProductoId { get; set; }

    [Column("cantidad")]
    public int Cantidad { get; set; }

    [Column("fecha_reserva")]
    public DateTimeOffset FechaReserva { get; set; }

    [Column("fecha_vencimiento")]
    public DateTimeOffset FechaVencimiento { get; set; }

    [Column("estado")]
    public string Estado { get; set; } = "RESERVADO";
}
