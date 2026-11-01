using ClubResenas.Domain.Enums;

namespace ClubResenas.Domain.Entities;

public class Suscripcion
{
    public int Id { get; set; }
    public string SuscriptorId { get; set; } = default!;
    public int PlanId { get; set; }
    public int PerfilAsesorId { get; set; }            // desnormalizado para consultar acceso rápido
    public EstadoSuscripcion Estado { get; set; } = EstadoSuscripcion.Pendiente;
    public DateTime FechaInicio { get; set; }
    public DateTime FechaVencimiento { get; set; }
    public DateTime? FechaCancelacion { get; set; }

    public Plan Plan { get; set; } = default!;
    public PerfilAsesor PerfilAsesor { get; set; } = default!;
    public ICollection<Pago> Pagos { get; set; } = new List<Pago>();

    public bool DaAccesoEn(DateTime ahoraUtc) =>
    (Estado == EstadoSuscripcion.Activa || Estado == EstadoSuscripcion.Cancelada)
    && FechaVencimiento > ahoraUtc;
}