namespace ClubResenas.Application.Predicciones;

/// <summary>Lo que el asesor escribe al crear o editar una predicción.</summary>
public record DatosPrediccion(
    string Titulo,
    string Resumen,
    string Contenido,
    int? CategoriaId,
    byte? Calificacion,
    string? ImagenUrl,
    bool EsGratuita);

public record FiltroPredicciones(
    string? SlugAsesor = null,
    string? SlugCategoria = null,
    string? Texto = null,
    int Pagina = 1,
    int TamanoPagina = 12);

/// <summary>Tarjeta del listado público: nunca incluye el contenido completo.</summary>
public record PrediccionResumenDto(
    int Id, string Titulo, string Resumen, byte? Calificacion, string? ImagenUrl,
    bool EsGratuita, string? Categoria, string Asesor, string SlugAsesor,
    DateTime? FechaPublicacion);

public record PrediccionPropiaDto(
    int Id, string Titulo, bool Publicada, bool EsGratuita, string? Categoria,
    DateTime FechaCreacion, DateTime? FechaPublicacion);

public record PrediccionEdicionDto(
    int Id, string Titulo, string Resumen, string Contenido, int? CategoriaId,
    byte? Calificacion, string? ImagenUrl, bool EsGratuita, bool Publicada);

/// <summary>Contenido es null salvo que PuedeLeer sea verdadero.</summary>
public record LecturaPrediccionDto(
    int Id, string Titulo, string Resumen, string? Contenido, byte? Calificacion,
    string? ImagenUrl, bool EsGratuita, string? Categoria, string Asesor,
    string SlugAsesor, DateTime? FechaPublicacion, bool PuedeLeer, MotivoAcceso Motivo);

public record CategoriaDto(int Id, string Nombre, string Slug);