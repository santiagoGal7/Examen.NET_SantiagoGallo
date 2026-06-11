namespace AutoTallerManager.Domain.Entities;

public class RepuestoReserva
{
    public int Id { get; set; }
    public int OrdenServicioId { get; set; }
    public int RepuestoId { get; set; }
    public int Cantidad { get; set; }
    public DateTime FechaReserva { get; set; } = DateTime.UtcNow;

    public virtual Repuesto? Repuesto { get; set; }
    public virtual OrdenServicio? OrdenServicio { get; set; }
}
