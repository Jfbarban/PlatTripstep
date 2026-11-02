using ClubResenas.Domain.Enums;
using System.Numerics;

namespace ClubResenas.Domain.Entities;

public class PerfilAsesor
{
    public int Id { get; set; }
    public string UsuarioId { get; set; } = default!;
    public string NombrePublico { get; set; } = default!;
    public string Slug { get; set; } = default!;          // para URLs: /p/mi-nombre
    public string? Biografia { get; set; }
    public string? AvatarUrl { get; set; }

    public string? Especialidad { get; set; }     // "Fútbol y NBA"
    public string? InstagramUrl { get; set; }
    public string? TelegramUrl { get; set; }
    public string? XUrl { get; set; }
    public string? YouTubeUrl { get; set; }

    public EstadoAsesor Estado { get; set; } = EstadoAsesor.Pendiente;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    public ICollection<Plan> Planes { get; set; } = new List<Plan>();
    public ICollection<Prediccion> Predicciones { get; set; } = new List<Prediccion>();
}