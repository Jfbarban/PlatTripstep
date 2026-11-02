using ClubResenas.Domain.Enums;

namespace ClubResenas.Application.Asesores;

public record PerfilAsesorDto(
    int Id,
    string UsuarioId,
    string NombrePublico,
    string Slug,
    string? Biografia,
    EstadoAsesor Estado,
    DateTime FechaCreacion);

/// <summary>Los campos que el asesor edita en su perfil (sirve para leer y para guardar).</summary>
public record DatosPerfilAsesor(
    string NombrePublico, string? Biografia, string? AvatarUrl, string? Especialidad,
    string? InstagramUrl, string? TelegramUrl, string? XUrl, string? YouTubeUrl);

public record FiltroCatalogo(string? Texto = null, int Pagina = 1, int TamanoPagina = 12);

public record AsesorCatalogoDto(
    int Id, string Nombre, string Slug, string? AvatarUrl, string? Especialidad, string? Biografia);

public record AsesorPublicoDto(
    int Id, string Nombre, string Slug, string? AvatarUrl, string? Especialidad, string? Biografia,
    string? InstagramUrl, string? TelegramUrl, string? XUrl, string? YouTubeUrl, DateTime FechaAlta);