using ClubResenas.Application.Abstractions;
using ClubResenas.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubResenas.Application.Estadisticas;



public class EstadisticasService : IEstadisticasService
{
    private readonly IAppDbContext _db;

    public EstadisticasService(IAppDbContext db) => _db = db;

    public async Task<EstadisticasAsesorDto?> ObtenerPorSlugAsync(
        string slugAsesor, DateTime? desde = null, DateTime? hasta = null, CancellationToken ct = default)
    {
        var perfilId = await _db.PerfilesAsesor
            .AsNoTracking()
            .Where(p => p.Slug == slugAsesor && p.Estado == EstadoAsesor.Aprobado)
            .Select(p => (int?)p.Id)
            .FirstOrDefaultAsync(ct);

        return perfilId is null ? null : await CalcularAsync(perfilId.Value, desde, hasta, ct);
    }

    public async Task<EstadisticasAsesorDto?> ObtenerMiasAsync(
        string usuarioId, DateTime? desde = null, DateTime? hasta = null, CancellationToken ct = default)
    {
        var perfilId = await _db.PerfilesAsesor
            .AsNoTracking()
            .Where(p => p.UsuarioId == usuarioId)
            .Select(p => (int?)p.Id)
            .FirstOrDefaultAsync(ct);

        return perfilId is null ? null : await CalcularAsync(perfilId.Value, desde, hasta, ct);
    }

    /// <param name="desde">Inclusive.</param>
    /// <param name="hasta">Exclusive.</param>
    private async Task<EstadisticasAsesorDto> CalcularAsync(
        int perfilId, DateTime? desde, DateTime? hasta, CancellationToken ct)
    {
        var consulta = _db.Predicciones
            .AsNoTracking()
            .Where(p => p.PerfilAsesorId == perfilId && p.Publicada);

        if (desde is DateTime d)
            consulta = consulta.Where(p => p.FechaEvento >= d);

        if (hasta is DateTime h)
            consulta = consulta.Where(p => p.FechaEvento < h);

        var filas = await consulta
            .Select(p => new FilaEstadistica(p.Id, p.FechaEvento, p.Resultado, p.Cuota, p.Unidades))
            .ToListAsync(ct);

        return CalculadoraEstadisticas.Calcular(filas);
    }
}