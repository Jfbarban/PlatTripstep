using ClubResenas.Domain.Enums;

namespace ClubResenas.Application.Predicciones;

/// <summary>Lo que el asesor escribe. La fecha del evento debe venir en UTC.</summary>
public record DatosPrediccion(
    string Evento, int CategoriaId, DateTime FechaEventoUtc, string Mercado,
    string Seleccion, decimal Cuota, decimal Unidades, string? Analisis, bool EsGratuita);

public record FiltroPredicciones(
    string? SlugAsesor = null, string? SlugCategoria = null, string? Texto = null,
    DateTime? Desde = null, DateTime? Hasta = null, bool MasProximosPrimero = false,
    int Pagina = 1, int TamanoPagina = 12,
    bool SoloGratuitas = false, bool SoloPendientes = false);

/// <summary>Tarjeta pública: nunca incluye selección, cuota, unidades ni análisis.</summary>
public record PrediccionResumenDto(
    int Id, string Evento, string Categoria, DateTime FechaEvento, string Mercado,
    bool EsGratuita, ResultadoPrediccion Resultado, string Asesor, string SlugAsesor,
    DateTime? FechaPublicacion);

public record PrediccionPropiaDto(
    int Id, string Evento, string Categoria, DateTime FechaEvento, string Mercado,
    bool EsGratuita, bool Publicada, ResultadoPrediccion Resultado, DateTime FechaCreacion);

public record PrediccionEdicionDto(
    int Id, string Evento, int CategoriaId, DateTime FechaEvento, string Mercado,
    string Seleccion, decimal Cuota, decimal Unidades, string? Analisis,
    bool EsGratuita, bool Publicada, ResultadoPrediccion Resultado);

/// <summary>Seleccion, Cuota, Unidades y Analisis son null salvo que PuedeLeer sea verdadero.</summary>
public record LecturaPrediccionDto(
    int Id, string Evento, string Categoria, DateTime FechaEvento, string Mercado,
    bool EsGratuita, ResultadoPrediccion Resultado, string Asesor, string SlugAsesor,
    DateTime? FechaPublicacion, string? Seleccion, decimal? Cuota, decimal? Unidades,
    string? Analisis, bool PuedeLeer, MotivoAcceso Motivo);

public record CategoriaDto(int Id, string Nombre, string Slug);

/// <summary>
/// Incluye selección, cuota y unidades: solo se devuelve para asesores con los que
/// el usuario tiene una membresía vigente.
/// </summary>
public record PrediccionFeedDto(
    int Id, string Evento, string Categoria, DateTime FechaEvento, string Mercado,
    string Seleccion, decimal Cuota, decimal Unidades, bool EsGratuita,
    ResultadoPrediccion Resultado, string Asesor, string SlugAsesor);

public record FiltroFeed(
    string? SlugAsesor = null, string? SlugCategoria = null,
    bool Proximas = true, int Pagina = 1, int TamanoPagina = 12);