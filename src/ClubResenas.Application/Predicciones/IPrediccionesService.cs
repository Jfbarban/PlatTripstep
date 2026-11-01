using ClubResenas.Application.Common;

namespace ClubResenas.Application.Predicciones;

public interface IPrediccionesService
{
    // ----- Asesor -----
    Task<Resultado<int>> CrearAsync(string usuarioId, DatosPrediccion datos, CancellationToken ct = default);
    Task<Resultado> EditarAsync(string usuarioId, int prediccionId, DatosPrediccion datos, CancellationToken ct = default);
    Task<Resultado> PublicarAsync(string usuarioId, int prediccionId, CancellationToken ct = default);
    Task<Resultado> DespublicarAsync(string usuarioId, int prediccionId, CancellationToken ct = default);
    Task<Resultado> EliminarAsync(string usuarioId, int prediccionId, CancellationToken ct = default);
    Task<List<PrediccionPropiaDto>> ListarMisPrediccionesAsync(string usuarioId, CancellationToken ct = default);
    Task<PrediccionEdicionDto?> ObtenerParaEditarAsync(string usuarioId, int prediccionId, CancellationToken ct = default);

    // ----- Lectores -----
    Task<ResultadoPaginado<PrediccionResumenDto>> ListarPublicasAsync(FiltroPredicciones filtro, CancellationToken ct = default);

    /// <summary>null si no existe o no es visible para quien pregunta.</summary>
    Task<LecturaPrediccionDto?> LeerAsync(int prediccionId, string? usuarioId, bool esAdministrador, CancellationToken ct = default);

    Task<List<CategoriaDto>> ListarCategoriasAsync(CancellationToken ct = default);
}