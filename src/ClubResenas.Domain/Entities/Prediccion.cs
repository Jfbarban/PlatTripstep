using ClubResenas.Domain.Entities;
using ClubResenas.Domain.Enums;

public class Prediccion
{
    public int Id { get; set; }
    public int PerfilAsesorId { get; set; }
    public int CategoriaId { get; set; }          // competición, p. ej. "Fútbol - Liga MX"

    // Visibles para todos
    public string Evento { get; set; } = default!;       // "América vs Chivas"
    public DateTime FechaEvento { get; set; }            // siempre en UTC
    public string Mercado { get; set; } = default!;      // "Resultado final", "Más/Menos goles"
    public bool EsGratuita { get; set; }

    // Solo para quien tiene acceso
    public string Seleccion { get; set; } = default!;    // "Gana América", "Más de 2.5"
    public decimal Cuota { get; set; }                   // formato decimal, p. ej. 1.85
    public decimal Unidades { get; set; }                // apuesta en unidades, p. ej. 1.5
    public string? Analisis { get; set; }

    // Ciclo de vida
    public bool Publicada { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime? FechaPublicacion { get; set; }
    public ResultadoPrediccion Resultado { get; set; } = ResultadoPrediccion.Pendiente;
    public DateTime? FechaResultado { get; set; }

    public PerfilAsesor PerfilAsesor { get; set; } = default!;
    public Categoria Categoria { get; set; } = default!;
}