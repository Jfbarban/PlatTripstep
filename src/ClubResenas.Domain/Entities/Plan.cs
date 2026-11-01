using ClubResenas.Domain.Enums;

namespace ClubResenas.Domain.Entities;

public class Plan
{
    public int Id { get; set; }
    public int PerfilAsesorId { get; set; }
    public string Nombre { get; set; } = default!;
    public string? Descripcion { get; set; }
    public decimal Precio { get; set; }
    public string Moneda { get; set; } = "MXN";
    public PeriodicidadPlan Periodicidad { get; set; } = PeriodicidadPlan.Mensual;
    public bool Activo { get; set; } = true;

    public PerfilAsesor PerfilAsesor { get; set; } = default!;
}