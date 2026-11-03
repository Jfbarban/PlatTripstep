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

    private DateTime Ahora() => _reloj.GetUtcNow().UtcDateTime;

    // =====================  ASESOR  =====================

    public async Task<Resultado<int>> CrearAsync(string usuarioId, DatosPrediccion datos, CancellationToken ct = default)
    {
        var ahora = Ahora();

        var error = await ValidarAsync(datos, ahora, ct);
        if (error is not null) return Resultado<int>.Falla(error);

        var (perfil, errorPerfil) = await ObtenerPerfilAprobadoAsync(usuarioId, ct);
        if (perfil is null) return Resultado<int>.Falla(errorPerfil!);

        var prediccion = new Prediccion { PerfilAsesorId = perfil.Id, FechaCreacion = ahora };
        Aplicar(prediccion, datos);

        _db.Predicciones.Add(prediccion);
        await _db.SaveChangesAsync(ct);
        return Resultado<int>.Ok(prediccion.Id);
    }

    public async Task<Resultado> EditarBorradorAsync(
        string usuarioId, int prediccionId, DatosPrediccion datos, CancellationToken ct = default)
    {
        var error = await ValidarAsync(datos, Ahora(), ct);
        if (error is not null) return Resultado.Falla(error);

        var (prediccion, errorPropia) = await ObtenerPropiaAsync(usuarioId, prediccionId, ct);
        if (prediccion is null) return Resultado.Falla(errorPropia!);

        if (prediccion.Publicada)
            return Resultado.Falla(
                "Una predicción publicada no se puede editar. Si hay un error, anúlala antes de que " +
                "empiece el evento y publica una nueva.");

        Aplicar(prediccion, datos);
        await _db.SaveChangesAsync(ct);
        return Resultado.Ok();
    }

    public async Task<Resultado> PublicarAsync(string usuarioId, int prediccionId, CancellationToken ct = default)
    {
        var (prediccion, error) = await ObtenerPropiaAsync(usuarioId, prediccionId, ct);
        if (prediccion is null) return Resultado.Falla(error!);

        if (prediccion.Publicada) return Resultado.Ok();

        var ahora = Ahora();
        if (prediccion.FechaEvento <= ahora)
            return Resultado.Falla("El evento ya comenzó: no se puede publicar una predicción sobre él.");

        if (!prediccion.EsGratuita)
        {
            var hayPlanActivo = await _db.Planes.AnyAsync(
                p => p.PerfilAsesorId == prediccion.PerfilAsesorId && p.Activo, ct);

            if (!hayPlanActivo)
                return Resultado.Falla(
                    "Para publicar una predicción de pago necesitas al menos un plan activo. " +
                    "Crea uno primero o márcala como gratuita.");
        }

        prediccion.Publicada = true;
        prediccion.FechaPublicacion = ahora;

        await _db.SaveChangesAsync(ct);
        return Resultado.Ok();
    }

    public async Task<Resultado> EliminarBorradorAsync(string usuarioId, int prediccionId, CancellationToken ct = default)
    {
        var (prediccion, error) = await ObtenerPropiaAsync(usuarioId, prediccionId, ct);
        if (prediccion is null) return Resultado.Falla(error!);

        if (prediccion.Publicada)
            return Resultado.Falla("Las predicciones publicadas no se eliminan; si es necesario, puedes anularlas.");

        _db.Predicciones.Remove(prediccion);
        await _db.SaveChangesAsync(ct);
        return Resultado.Ok();
    }

    public async Task<Resultado> RegistrarResultadoAsync(
        string usuarioId, int prediccionId, ResultadoPrediccion resultado, CancellationToken ct = default)
    {
        if (resultado is not (ResultadoPrediccion.Ganada or ResultadoPrediccion.Perdida or ResultadoPrediccion.Nula))
            return Resultado.Falla("El resultado debe ser ganada, perdida o nula. Para retirar una predicción usa Anular.");

        var (prediccion, error) = await ObtenerPropiaAsync(usuarioId, prediccionId, ct);
        if (prediccion is null) return Resultado.Falla(error!);

        if (!prediccion.Publicada)
            return Resultado.Falla("Solo se registra el resultado de predicciones publicadas.");

        if (prediccion.Resultado != ResultadoPrediccion.Pendiente)
            return Resultado.Falla("Esta predicción ya tiene resultado. Si hay un error, contacta a un administrador.");

        var ahora = Ahora();
        if (prediccion.FechaEvento > ahora)
            return Resultado.Falla("El evento aún no ha comenzado: todavía no se puede registrar el resultado.");

        prediccion.Resultado = resultado;
        prediccion.FechaResultado = ahora;

        await _db.SaveChangesAsync(ct);
        return Resultado.Ok();
    }

    public async Task<Resultado> AnularAsync(string usuarioId, int prediccionId, CancellationToken ct = default)
    {
        var (prediccion, error) = await ObtenerPropiaAsync(usuarioId, prediccionId, ct);
        if (prediccion is null) return Resultado.Falla(error!);

        if (!prediccion.Publicada)
            return Resultado.Falla("Un borrador no se anula, se elimina.");

        if (prediccion.Resultado == ResultadoPrediccion.Anulada)
            return Resultado.Ok();

        if (prediccion.Resultado != ResultadoPrediccion.Pendiente)
            return Resultado.Falla("No se puede anular una predicción que ya tiene resultado.");

        var ahora = Ahora();
        if (prediccion.FechaEvento <= ahora)
            return Resultado.Falla(
                "El evento ya comenzó: solo puedes registrar su resultado " +
                "(si fue suspendido, márcalo como nula).");

        prediccion.Resultado = ResultadoPrediccion.Anulada;
        prediccion.FechaResultado = ahora;

        await _db.SaveChangesAsync(ct);
        return Resultado.Ok();
    }

    public async Task<List<PrediccionPropiaDto>> ListarMisPrediccionesAsync(string usuarioId, CancellationToken ct = default)
    {
        return await _db.Predicciones
            .AsNoTracking()
            .Where(p => p.PerfilAsesor.UsuarioId == usuarioId)
            .OrderByDescending(p => p.FechaEvento)
            .Select(p => new PrediccionPropiaDto(
                p.Id, p.Evento, p.Categoria.Nombre, p.FechaEvento, p.Mercado,
                p.EsGratuita, p.Publicada, p.Resultado, p.FechaCreacion))
            .ToListAsync(ct);
    }

    public async Task<PrediccionEdicionDto?> ObtenerParaEditarAsync(string usuarioId, int prediccionId, CancellationToken ct = default)
    {
        var (p, _) = await ObtenerPropiaAsync(usuarioId, prediccionId, ct);
        if (p is null) return null;

        return new PrediccionEdicionDto(
            p.Id, p.Evento, p.CategoriaId, p.FechaEvento, p.Mercado, p.Seleccion, p.Cuota,
            p.Unidades, p.Analisis, p.EsGratuita, p.Publicada, p.Resultado);
    }

    // =====================  CLIENTES Y PÚBLICO  =====================

    public async Task<ResultadoPaginado<PrediccionResumenDto>> ListarPublicasAsync(
        FiltroPredicciones filtro, CancellationToken ct = default)
    {
        var consulta = _db.Predicciones
            .AsNoTracking()
            .Where(p => p.Publicada && p.PerfilAsesor.Estado == EstadoAsesor.Aprobado);

        if (!string.IsNullOrWhiteSpace(filtro.SlugAsesor))
            consulta = consulta.Where(p => p.PerfilAsesor.Slug == filtro.SlugAsesor);

        if (!string.IsNullOrWhiteSpace(filtro.SlugCategoria))
            consulta = consulta.Where(p => p.Categoria.Slug == filtro.SlugCategoria);

        if (!string.IsNullOrWhiteSpace(filtro.Texto))
        {
            // Solo se busca en el evento: buscar en la selección permitiría adivinar picks de pago.
            // Se compara en minúsculas para que no distinga mayúsculas en ningún proveedor.
            var texto = filtro.Texto.Trim().ToLower();
            consulta = consulta.Where(p => p.Evento.ToLower().Contains(texto));
        }

        if (filtro.Desde is DateTime desde)
            consulta = consulta.Where(p => p.FechaEvento >= desde);

        if (filtro.Hasta is DateTime hasta)
            consulta = consulta.Where(p => p.FechaEvento < hasta);

        if (filtro.SoloGratuitas)
            consulta = consulta.Where(p => p.EsGratuita);

        if (filtro.SoloPendientes)
            consulta = consulta.Where(p => p.Resultado == ResultadoPrediccion.Pendiente);

        var ordenada = filtro.MasProximosPrimero
            ? consulta.OrderBy(p => p.FechaEvento).ThenBy(p => p.Id)
            : consulta.OrderByDescending(p => p.FechaEvento).ThenByDescending(p => p.Id);

        var pagina = Math.Max(1, filtro.Pagina);
        var tamano = Math.Clamp(filtro.TamanoPagina, 1, 50);

        var total = await consulta.CountAsync(ct);

        var items = await ordenada
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .Select(p => new PrediccionResumenDto(
                p.Id, p.Evento, p.Categoria.Nombre, p.FechaEvento, p.Mercado, p.EsGratuita,
                p.Resultado, p.PerfilAsesor.NombrePublico, p.PerfilAsesor.Slug, p.FechaPublicacion))
            .ToListAsync(ct);

        return new ResultadoPaginado<PrediccionResumenDto>(items, total, pagina, tamano);
    }

    public async Task<ResultadoPaginado<PrediccionFeedDto>> ListarFeedAsync(
    string usuarioId, FiltroFeed filtro, CancellationToken ct = default)
    {
        var ahora = Ahora();

        // Asesores con los que tengo una membresía vigente (activa, o cancelada con tiempo restante)
        var asesoresConAcceso = _db.Suscripciones
            .Where(s => s.SuscriptorId == usuarioId
                     && (s.Estado == EstadoSuscripcion.Activa || s.Estado == EstadoSuscripcion.Cancelada)
                     && s.FechaVencimiento > ahora)
            .Select(s => s.PerfilAsesorId);

        var consulta = _db.Predicciones
            .AsNoTracking()
            .Where(p => p.Publicada
                     && p.PerfilAsesor.Estado == EstadoAsesor.Aprobado
                     && asesoresConAcceso.Contains(p.PerfilAsesorId));

        if (!string.IsNullOrWhiteSpace(filtro.SlugAsesor))
            consulta = consulta.Where(p => p.PerfilAsesor.Slug == filtro.SlugAsesor);

        if (!string.IsNullOrWhiteSpace(filtro.SlugCategoria))
            consulta = consulta.Where(p => p.Categoria.Slug == filtro.SlugCategoria);

        // "Próximas": eventos que aún no empiezan. "Historial": los que ya empezaron.
        consulta = filtro.Proximas
            ? consulta.Where(p => p.FechaEvento > ahora)
            : consulta.Where(p => p.FechaEvento <= ahora);

        var total = await consulta.CountAsync(ct);

        var ordenada = filtro.Proximas
            ? consulta.OrderBy(p => p.FechaEvento).ThenBy(p => p.Id)
            : consulta.OrderByDescending(p => p.FechaEvento).ThenByDescending(p => p.Id);

        var pagina = Math.Max(1, filtro.Pagina);
        var tamano = Math.Clamp(filtro.TamanoPagina, 1, 50);

        var items = await ordenada
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .Select(p => new PrediccionFeedDto(
                p.Id, p.Evento, p.Categoria.Nombre, p.FechaEvento, p.Mercado,
                p.Seleccion, p.Cuota, p.Unidades, p.EsGratuita, p.Resultado,
                p.PerfilAsesor.NombrePublico, p.PerfilAsesor.Slug))
            .ToListAsync(ct);

        return new ResultadoPaginado<PrediccionFeedDto>(items, total, pagina, tamano);
    }

    public async Task<LecturaPrediccionDto?> LeerAsync(
        int prediccionId, string? usuarioId, bool esAdministrador, CancellationToken ct = default)
    {
        var acceso = await _acceso.VerificarAsync(prediccionId, usuarioId, esAdministrador, ct);
        if (acceso.Motivo == MotivoAcceso.PrediccionNoEncontrada)
            return null;

        // Primero solo los datos públicos
        var datos = await _db.Predicciones
            .AsNoTracking()
            .Where(p => p.Id == prediccionId)
            .Select(p => new
            {
                p.Id,
                p.Evento,
                p.FechaEvento,
                p.Mercado,
                p.EsGratuita,
                p.Resultado,
                p.FechaPublicacion,
                Categoria = p.Categoria.Nombre,
                Asesor = p.PerfilAsesor.NombrePublico,
                Slug = p.PerfilAsesor.Slug,
                EstadoPerfil = p.PerfilAsesor.Estado
            })
            .FirstOrDefaultAsync(ct);

        if (datos is null)
            return null;

        // Un asesor suspendido desaparece para todos, salvo los administradores
        if (datos.EstadoPerfil != EstadoAsesor.Aprobado && !esAdministrador)
            return null;

        // Lo protegido solo se lee de la base de datos si el acceso está permitido
        string? seleccion = null, analisis = null;
        decimal? cuota = null, unidades = null;

        if (acceso.Permitido)
        {
            var secreto = await _db.Predicciones
                .AsNoTracking()
                .Where(p => p.Id == prediccionId)
                .Select(p => new { p.Seleccion, p.Cuota, p.Unidades, p.Analisis })
                .FirstAsync(ct);

            seleccion = secreto.Seleccion;
            cuota = secreto.Cuota;
            unidades = secreto.Unidades;
            analisis = secreto.Analisis;
        }

        return new LecturaPrediccionDto(
            datos.Id, datos.Evento, datos.Categoria, datos.FechaEvento, datos.Mercado,
            datos.EsGratuita, datos.Resultado, datos.Asesor, datos.Slug, datos.FechaPublicacion,
            seleccion, cuota, unidades, analisis, acceso.Permitido, acceso.Motivo);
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

    private static DateTime AUtc(DateTime fecha) =>
        fecha.Kind == DateTimeKind.Local ? fecha.ToUniversalTime() : fecha;

    private async Task<string?> ValidarAsync(DatosPrediccion d, DateTime ahora, CancellationToken ct)
    {
        if ((d.Evento?.Trim().Length ?? 0) is < 3 or > 200)
            return "El evento debe tener entre 3 y 200 caracteres.";

        if ((d.Mercado?.Trim().Length ?? 0) is < 3 or > 100)
            return "El tipo de apuesta debe tener entre 3 y 100 caracteres.";

        if ((d.Seleccion?.Trim().Length ?? 0) is < 2 or > 200)
            return "La selección debe tener entre 2 y 200 caracteres.";

        if (d.Cuota < 1.01m || d.Cuota > 1000m)
            return "La cuota debe estar entre 1.01 y 1000.";

        if (d.Unidades < 0.1m || d.Unidades > 10m)
            return "Las unidades deben estar entre 0.1 y 10.";

        if ((d.Analisis?.Trim().Length ?? 0) > 5000)
            return "El análisis no puede pasar de 5.000 caracteres.";

        var fechaEvento = AUtc(d.FechaEventoUtc);
        if (fechaEvento <= ahora)
            return "La fecha del evento debe estar en el futuro.";
        if (fechaEvento > ahora.AddYears(1))
            return "La fecha del evento no puede ser mayor a un año.";

        if (!await _db.Categorias.AnyAsync(c => c.Id == d.CategoriaId, ct))
            return "La competición seleccionada no existe.";

        return null;
    }

    private static void Aplicar(Prediccion p, DatosPrediccion d)
    {
        p.Evento = d.Evento.Trim();
        p.CategoriaId = d.CategoriaId;
        p.FechaEvento = AUtc(d.FechaEventoUtc);
        p.Mercado = d.Mercado.Trim();
        p.Seleccion = d.Seleccion.Trim();
        p.Cuota = decimal.Round(d.Cuota, 2);
        p.Unidades = decimal.Round(d.Unidades, 2);
        p.Analisis = string.IsNullOrWhiteSpace(d.Analisis) ? null : d.Analisis.Trim();
        p.EsGratuita = d.EsGratuita;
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

    private async Task<(Prediccion? Prediccion, string? Error)> ObtenerPropiaAsync(
        string usuarioId, int prediccionId, CancellationToken ct)
    {
        var prediccion = await _db.Predicciones
            .Include(p => p.PerfilAsesor)
            .FirstOrDefaultAsync(p => p.Id == prediccionId && p.PerfilAsesor.UsuarioId == usuarioId, ct);

        // Mismo mensaje si no existe o es ajena: no revelamos qué ids existen
        if (prediccion is null)
            return (null, "La predicción no existe o no te pertenece.");

        if (prediccion.PerfilAsesor.Estado != EstadoAsesor.Aprobado)
            return (null, "Tu perfil de asesor no está activo.");

        return (prediccion, null);
    }
}