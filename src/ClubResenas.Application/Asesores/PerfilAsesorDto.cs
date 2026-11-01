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