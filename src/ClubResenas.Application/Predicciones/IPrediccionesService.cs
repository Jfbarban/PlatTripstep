using ClubResenas.Application.Common;
using ClubResenas.Domain.Enums;

namespace ClubResenas.Application.Predicciones;

public interface IPrediccionesService
{
    // ----- Asesor -----
    Task<Resultado<int>> CrearAsync(string usuarioId, DatosPrediccion datos, CancellationToken ct = default);
    Task<Resultado> EditarBorradorAsync(string usuarioId, int prediccionId, DatosPrediccion datos, CancellationToken ct = default);
    Task<Resultado> PublicarAsync(string usuarioId, int prediccionId, CancellationToken ct = default);
    Task<Resultado> EliminarBorradorAsync(string usuarioId, int prediccionId, CancellationToken ct = default);
    Task<Resultado> RegistrarResultadoAsync(string usuarioId, int prediccionId, ResultadoPrediccion resultado, CancellationToken ct = default);
    Task<Resultado> AnularAsync(string usuarioId, int prediccionId, CancellationToken ct = default);
    Task<List<PrediccionPropiaDto>> ListarMisPrediccionesAsync(string usuarioId, CancellationToken ct = default);
    Task<PrediccionEdicionDto?> ObtenerParaEditarAsync(string usuarioId, int prediccionId, CancellationToken ct = default);

    // ----- Clientes y público -----
    Task<ResultadoPaginado<PrediccionResumenDto>> ListarPublicasAsync(FiltroPredicciones filtro, CancellationToken ct = default);

    /// <summary>null si no existe o no es visible para quien pregunta.</summary>
    Task<LecturaPrediccionDto?> LeerAsync(int prediccionId, string? usuarioId, bool esAdministrador, CancellationToken ct = default);

    Task<List<CategoriaDto>> ListarCategoriasAsync(CancellationToken ct = default);

    Task<ResultadoPaginado<PrediccionFeedDto>> ListarFeedAsync(
    string usuarioId, FiltroFeed filtro, CancellationToken ct = default);
}