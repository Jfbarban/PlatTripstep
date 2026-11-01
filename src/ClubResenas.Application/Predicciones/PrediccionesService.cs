using ClubResenas.Application.Abstractions;
using ClubResenas.Application.Common;
using ClubResenas.Domain.Entities;
using ClubResenas.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubResenas.Application.Predicciones;

public class PrediccionesService : IPrediccionesService
{
    private readonly IAppDbContext _db;
    private readonly IAccesoPrediccionesService _acceso;
    private readonly TimeProvider _reloj;

    public PrediccionesService(IAppDbContext db, IAccesoPrediccionesService acceso, TimeProvider reloj)
    {
        _db = db;
        _acceso = acceso;
        _reloj = reloj;
    }

    // =====================  PUBLICADOR  =====================

    public async Task<Resultado<int>> CrearAsync(string usuarioId, DatosPrediccion datos, CancellationToken ct = default)
    {
        var error = await ValidarAsync(datos, ct);
        if (error is not null) return Resultado<int>.Falla(error);

        var (perfil, errorPerfil) = await ObtenerPerfilAprobadoAsync(usuarioId, ct);
        if (perfil is null) return Resultado<int>.Falla(errorPerfil!);

        var prediccion = new Prediccion
        {
            PerfilAsesorId = perfil.Id,
            FechaCreacion = _reloj.GetUtcNow().UtcDateTime,
            Publicada = false
        };
        Aplicar(prediccion, datos);

        _db.Predicciones.Add(prediccion);
        await _db.SaveChangesAsync(ct);
        return Resultado<int>.Ok(prediccion.Id);
    }

    public async Task<Resultado> EditarAsync(string usuarioId, int prediccionId, DatosPrediccion datos, CancellationToken ct = default)
    {
        var error = await ValidarAsync(datos, ct);
        if (error is not null) return Resultado.Falla(error);

        var (prediccion, errorPrediccion) = await ObtenerPrediccionPropiaAsync(usuarioId, prediccionId, ct);
        if (prediccion is null) return Resultado.Falla(errorPrediccion!);

        Aplicar(prediccion, datos);
        await _db.SaveChangesAsync(ct);
        return Resultado.Ok();
    }

    public async Task<Resultado> PublicarAsync(string usuarioId, int prediccionId, CancellationToken ct = default)
    {
        var (prediccion, error) = await ObtenerPrediccionPropiaAsync(usuarioId, prediccionId, ct);
        if (prediccion is null) return Resultado.Falla(error!);

        if (prediccion.Publicada) return Resultado.Ok();

        if (!prediccion.EsGratuita)
        {
            var hayPlanActivo = await _db.Planes.AnyAsync(
                p => p.PerfilAsesorId == prediccion.PerfilAsesorId && p.Activo, ct);

            if (!hayPlanActivo)
                return Resultado.Falla(
                    "Para publicar una predicción de pago necesitas al menos un plan activo. " +
                    "Crea uno primero o marca la predicción como gratuita.");
        }

        prediccion.Publicada = true;
        prediccion.FechaPublicacion ??= _reloj.GetUtcNow().UtcDateTime;   // solo la primera vez

        await _db.SaveChangesAsync(ct);
        return Resultado.Ok();
    }

    public async Task<Resultado> DespublicarAsync(string usuarioId, int prediccionId, CancellationToken ct = default)
    {
        var (prediccion, error) = await ObtenerPrediccionPropiaAsync(usuarioId, prediccionId, ct);
        if (prediccion is null) return Resultado.Falla(error!);

        prediccion.Publicada = false;
        await _db.SaveChangesAsync(ct);
        return Resultado.Ok();
    }

    public async Task<Resultado> EliminarAsync(string usuarioId, int prediccionId, CancellationToken ct = default)
    {
        var (prediccion, error) = await ObtenerPrediccionPropiaAsync(usuarioId, prediccionId, ct);
        if (prediccion is null) return Resultado.Falla(error!);

        _db.Predicciones.Remove(prediccion);
        await _db.SaveChangesAsync(ct);
        return Resultado.Ok();
    }

    public async Task<List<PrediccionPropiaDto>> ListarMisPrediccionesAsync(string usuarioId, CancellationToken ct = default)
    {
        return await _db.Predicciones
            .AsNoTracking()
            .Where(r => r.PerfilAsesor.UsuarioId == usuarioId)
            .OrderByDescending(r => r.FechaCreacion)
            .Select(r => new PrediccionPropiaDto(
                r.Id, r.Titulo, r.Publicada, r.EsGratuita,
                r.Categoria != null ? r.Categoria.Nombre : null,
                r.FechaCreacion, r.FechaPublicacion))
            .ToListAsync(ct);
    }

    public async Task<PrediccionEdicionDto?> ObtenerParaEditarAsync(string usuarioId, int prediccionId, CancellationToken ct = default)
    {
        var (prediccion, _) = await ObtenerPrediccionPropiaAsync(usuarioId, prediccionId, ct);
        if (prediccion is null) return null;

        return new PrediccionEdicionDto(
            prediccion.Id, prediccion.Titulo, prediccion.Resumen, prediccion.Contenido, prediccion.CategoriaId,
            prediccion.Calificacion, prediccion.ImagenUrl, prediccion.EsGratuita, prediccion.Publicada);
    }

    // =====================  LECTORES  =====================

    public async Task<ResultadoPaginado<PrediccionResumenDto>> ListarPublicasAsync(FiltroPredicciones filtro, CancellationToken ct = default)
    {
        var consulta = _db.Predicciones
            .AsNoTracking()
            .Where(r => r.Publicada && r.PerfilAsesor.Estado == EstadoAsesor.Aprobado);

        if (!string.IsNullOrWhiteSpace(filtro.SlugAsesor))
            consulta = consulta.Where(r => r.PerfilAsesor.Slug == filtro.SlugAsesor);

        if (!string.IsNullOrWhiteSpace(filtro.SlugCategoria))
            consulta = consulta.Where(r => r.Categoria != null && r.Categoria.Slug == filtro.SlugCategoria);

        if (!string.IsNullOrWhiteSpace(filtro.Texto))
        {
            var texto = filtro.Texto.Trim();
            consulta = consulta.Where(r => r.Titulo.Contains(texto) || r.Resumen.Contains(texto));
        }

        var pagina = Math.Max(1, filtro.Pagina);
        var tamano = Math.Clamp(filtro.TamanoPagina, 1, 50);

        var total = await consulta.CountAsync(ct);

        var items = await consulta
            .OrderByDescending(r => r.FechaPublicacion)
            .ThenByDescending(r => r.Id)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .Select(r => new PrediccionResumenDto(
                r.Id, r.Titulo, r.Resumen, r.Calificacion, r.ImagenUrl, r.EsGratuita,
                r.Categoria != null ? r.Categoria.Nombre : null,
                r.PerfilAsesor.NombrePublico, r.PerfilAsesor.Slug,
                r.FechaPublicacion))
            .ToListAsync(ct);

        return new ResultadoPaginado<PrediccionResumenDto>(items, total, pagina, tamano);
    }

    public async Task<LecturaPrediccionDto?> LeerAsync(int prediccionId, string? usuarioId, bool esAdministrador, CancellationToken ct = default)
    {
        var acceso = await _acceso.VerificarAsync(prediccionId, usuarioId, esAdministrador, ct);
        if (acceso.Motivo == MotivoAcceso.PrediccionNoEncontrada)
            return null;

        // Se consultan los datos SIN el contenido completo
        var datos = await _db.Predicciones
            .AsNoTracking()
            .Where(r => r.Id == prediccionId)
            .Select(r => new
            {
                r.Id,
                r.Titulo,
                r.Resumen,
                r.Calificacion,
                r.ImagenUrl,
                r.EsGratuita,
                r.FechaPublicacion,
                Categoria = r.Categoria != null ? r.Categoria.Nombre : null,
                Asesor = r.PerfilAsesor.NombrePublico,
                Slug = r.PerfilAsesor.Slug,
                EstadoPerfil = r.PerfilAsesor.Estado
            })
            .FirstOrDefaultAsync(ct);

        if (datos is null)
            return null;

        // Un asesor suspendido desaparece para todos, salvo los administradores
        if (datos.EstadoPerfil != EstadoAsesor.Aprobado && !esAdministrador)
            return null;

        // El contenido solo se lee de la base si el acceso está permitido
        string? contenido = null;
        if (acceso.Permitido)
        {
            contenido = await _db.Predicciones
                .AsNoTracking()
                .Where(r => r.Id == prediccionId)
                .Select(r => r.Contenido)
                .FirstAsync(ct);
        }

        return new LecturaPrediccionDto(
            datos.Id, datos.Titulo, datos.Resumen, contenido, datos.Calificacion, datos.ImagenUrl,
            datos.EsGratuita, datos.Categoria, datos.Asesor, datos.Slug, datos.FechaPublicacion,
            acceso.Permitido, acceso.Motivo);
    }

    public async Task<List<CategoriaDto>> ListarCategoriasAsync(CancellationToken ct = default)
    {
        return await _db.Categorias
            .AsNoTracking()
            .OrderBy(c => c.Nombre)
            .Select(c => new CategoriaDto(c.Id, c.Nombre, c.Slug))
            .ToListAsync(ct);
    }

    // =====================  AUXILIARES  =====================

    private async Task<string?> ValidarAsync(DatosPrediccion d, CancellationToken ct)
    {
        var titulo = d.Titulo?.Trim() ?? "";
        if (titulo.Length is < 3 or > 200)
            return "El título debe tener entre 3 y 200 caracteres.";

        var resumen = d.Resumen?.Trim() ?? "";
        if (resumen.Length is < 10 or > 600)
            return "El resumen debe tener entre 10 y 600 caracteres.";

        var contenido = d.Contenido?.Trim() ?? "";
        if (contenido.Length is < 50 or > 50_000)
            return "El contenido debe tener entre 50 y 50.000 caracteres.";

        if (d.Calificacion is < 1 or > 5)
            return "La calificación debe estar entre 1 y 5.";

        if (!string.IsNullOrWhiteSpace(d.ImagenUrl))
        {
            var url = d.ImagenUrl.Trim();
            var esUrlValida = url.Length <= 500
                && Uri.TryCreate(url, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

            if (!esUrlValida)
                return "La imagen debe ser una URL http o https válida (máximo 500 caracteres).";
        }

        if (d.CategoriaId is int categoriaId &&
            !await _db.Categorias.AnyAsync(c => c.Id == categoriaId, ct))
            return "La categoría seleccionada no existe.";

        return null;
    }

    private static void Aplicar(Prediccion prediccion, DatosPrediccion d)
    {
        prediccion.Titulo = d.Titulo.Trim();
        prediccion.Resumen = d.Resumen.Trim();
        prediccion.Contenido = d.Contenido.Trim();
        prediccion.CategoriaId = d.CategoriaId;
        prediccion.Calificacion = d.Calificacion;
        prediccion.ImagenUrl = string.IsNullOrWhiteSpace(d.ImagenUrl) ? null : d.ImagenUrl.Trim();
        prediccion.EsGratuita = d.EsGratuita;
    }

    private async Task<(PerfilAsesor? Perfil, string? Error)> ObtenerPerfilAprobadoAsync(
        string usuarioId, CancellationToken ct)
    {
        var perfil = await _db.PerfilesAsesor.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);

        if (perfil is null)
            return (null, "Primero debes crear tu perfil de asesor.");
        if (perfil.Estado != EstadoAsesor.Aprobado)
            return (null, "Tu perfil de asesor aún no está aprobado o está suspendido.");

        return (perfil, null);
    }

    private async Task<(Prediccion? Prediccion, string? Error)> ObtenerPrediccionPropiaAsync(
        string usuarioId, int prediccionId, CancellationToken ct)
    {
        var prediccion = await _db.Predicciones
            .Include(r => r.PerfilAsesor)
            .FirstOrDefaultAsync(r => r.Id == prediccionId && r.PerfilAsesor.UsuarioId == usuarioId, ct);

        // Mismo mensaje si no existe o es ajena: no revelamos qué ids existen
        if (prediccion is null)
            return (null, "La predicción no existe o no te pertenece.");

        if (prediccion.PerfilAsesor.Estado != EstadoAsesor.Aprobado)
            return (null, "Tu perfil de asesor no está activo.");

        return (prediccion, null);
    }
}