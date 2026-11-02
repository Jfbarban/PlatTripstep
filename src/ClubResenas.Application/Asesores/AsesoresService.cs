using ClubResenas.Application.Abstractions;
using ClubResenas.Application.Common;
using ClubResenas.Domain.Entities;
using ClubResenas.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubResenas.Application.Asesores
{
    public class AsesoresService : IAsesoresService
    {
        private readonly IAppDbContext _db;
        private readonly IGestorRoles _roles;

        public AsesoresService(IAppDbContext db, IGestorRoles roles)
        {
            _db = db;
            _roles = roles;
        }

        public async Task<AsesorPublicoDto?> ObtenerPublicoPorSlugAsync(string slug, CancellationToken ct = default)
        {
            // Los slugs se generan en minúsculas; así la dirección funciona aunque la escriban distinto
            var limpio = (slug ?? "").Trim().ToLowerInvariant();

            return await _db.PerfilesAsesor
                .AsNoTracking()
                .Where(p => p.Slug == limpio && p.Estado == EstadoAsesor.Aprobado)
                .Select(p => new AsesorPublicoDto(
                    p.Id, p.NombrePublico, p.Slug, p.AvatarUrl, p.Especialidad, p.Biografia,
                    p.InstagramUrl, p.TelegramUrl, p.XUrl, p.YouTubeUrl, p.FechaCreacion))
                .FirstOrDefaultAsync(ct);
        }

        public async Task<DatosPerfilAsesor?> ObtenerDatosEditablesAsync(string usuarioId, CancellationToken ct = default)
        {
            return await _db.PerfilesAsesor
                .AsNoTracking()
                .Where(p => p.UsuarioId == usuarioId)
                .Select(p => new DatosPerfilAsesor(
                    p.NombrePublico, p.Biografia, p.AvatarUrl, p.Especialidad,
                    p.InstagramUrl, p.TelegramUrl, p.XUrl, p.YouTubeUrl))
                .FirstOrDefaultAsync(ct);
        }

        public async Task<Resultado> ActualizarPerfilAsync(string usuarioId, DatosPerfilAsesor d, CancellationToken ct = default)
        {
            var error = ValidarPerfil(d);
            if (error is not null) return Resultado.Falla(error);

            var perfil = await _db.PerfilesAsesor.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);
            if (perfil is null)
                return Resultado.Falla("Primero debes crear tu perfil de asesor.");
            if (perfil.Estado == EstadoAsesor.Suspendido)
                return Resultado.Falla("Tu perfil está suspendido y no se puede modificar.");

            // El Slug no cambia nunca: el nombre puede cambiar, pero la dirección pública es estable
            perfil.NombrePublico = d.NombrePublico.Trim();
            perfil.Biografia = Limpio(d.Biografia);
            perfil.AvatarUrl = Limpio(d.AvatarUrl);
            perfil.Especialidad = Limpio(d.Especialidad);
            perfil.InstagramUrl = Limpio(d.InstagramUrl);
            perfil.TelegramUrl = Limpio(d.TelegramUrl);
            perfil.XUrl = Limpio(d.XUrl);
            perfil.YouTubeUrl = Limpio(d.YouTubeUrl);

            await _db.SaveChangesAsync(ct);
            return Resultado.Ok();
        }

        public async Task<ResultadoPaginado<AsesorCatalogoDto>> ListarCatalogoAsync(
            FiltroCatalogo filtro, CancellationToken ct = default)
        {
            var consulta = _db.PerfilesAsesor
                .AsNoTracking()
                .Where(p => p.Estado == EstadoAsesor.Aprobado);

            if (!string.IsNullOrWhiteSpace(filtro.Texto))
            {
                // Se compara en minúsculas para que la búsqueda no distinga mayúsculas en ningún proveedor
                var texto = filtro.Texto.Trim().ToLower();
                consulta = consulta.Where(p =>
                    p.NombrePublico.ToLower().Contains(texto) ||
                    (p.Especialidad != null && p.Especialidad.ToLower().Contains(texto)));
            }

            var pagina = Math.Max(1, filtro.Pagina);
            var tamano = Math.Clamp(filtro.TamanoPagina, 1, 50);

            var total = await consulta.CountAsync(ct);

            var items = await consulta
                .OrderBy(p => p.NombrePublico).ThenBy(p => p.Id)
                .Skip((pagina - 1) * tamano)
                .Take(tamano)
                .Select(p => new AsesorCatalogoDto(
                    p.Id, p.NombrePublico, p.Slug, p.AvatarUrl, p.Especialidad, p.Biografia))
                .ToListAsync(ct);

            return new ResultadoPaginado<AsesorCatalogoDto>(items, total, pagina, tamano);
        }

        private static string? Limpio(string? texto) =>
            string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

        private static string? ValidarPerfil(DatosPerfilAsesor d)
        {
            if ((d.NombrePublico?.Trim().Length ?? 0) is < 3 or > 100)
                return "El nombre público debe tener entre 3 y 100 caracteres.";
            if ((d.Biografia?.Trim().Length ?? 0) > 1000)
                return "La biografía no puede pasar de 1000 caracteres.";
            if ((d.Especialidad?.Trim().Length ?? 0) > 100)
                return "La especialidad no puede pasar de 100 caracteres.";
            if (!UrlHelper.EsHttpValida(d.AvatarUrl, 500))
                return "La foto debe ser una URL http o https válida.";
            if (!UrlHelper.EsHttpValida(d.InstagramUrl, 300))
                return "El enlace de Instagram debe ser una URL http o https válida.";
            if (!UrlHelper.EsHttpValida(d.TelegramUrl, 300))
                return "El enlace de Telegram debe ser una URL http o https válida.";
            if (!UrlHelper.EsHttpValida(d.XUrl, 300))
                return "El enlace de X debe ser una URL http o https válida.";
            if (!UrlHelper.EsHttpValida(d.YouTubeUrl, 300))
                return "El enlace de YouTube debe ser una URL http o https válida.";

            return null;
        }

        public async Task<PerfilAsesorDto?> ObtenerMiPerfilAsync(string usuarioId, CancellationToken ct = default)
        {
            return await _db.PerfilesAsesor
                .AsNoTracking()
                .Where(p => p.UsuarioId == usuarioId)
                .Select(p => new PerfilAsesorDto(
                    p.Id, p.UsuarioId, p.NombrePublico, p.Slug, p.Biografia, p.Estado, p.FechaCreacion))
                .FirstOrDefaultAsync(ct);
        }

        public async Task<List<PerfilAsesorDto>> ListarAsync(EstadoAsesor? estado, CancellationToken ct = default)
        {
            var consulta = _db.PerfilesAsesor.AsNoTracking();

            if (estado is not null)
                consulta = consulta.Where(p => p.Estado == estado.Value);

            return await consulta
                .OrderBy(p => p.FechaCreacion)
                .Select(p => new PerfilAsesorDto(
                    p.Id, p.UsuarioId, p.NombrePublico, p.Slug, p.Biografia, p.Estado, p.FechaCreacion))
                .ToListAsync(ct);
        }

        public async Task<Resultado<int>> SolicitarPerfilAsync(
            string usuarioId, string nombrePublico, string? biografia, CancellationToken ct = default)
        {
            nombrePublico = nombrePublico?.Trim() ?? "";

            if (nombrePublico.Length is < 3 or > 100)
                return Resultado<int>.Falla("El nombre público debe tener entre 3 y 100 caracteres.");

            if (biografia?.Length > 1000)
                return Resultado<int>.Falla("La biografía no puede pasar de 1000 caracteres.");

            var yaTienePerfil = await _db.PerfilesAsesor.AnyAsync(p => p.UsuarioId == usuarioId, ct);
            if (yaTienePerfil)
                return Resultado<int>.Falla("Este usuario ya tiene un perfil de asesor.");

            var perfil = new PerfilAsesor
            {
                UsuarioId = usuarioId,
                NombrePublico = nombrePublico,
                Slug = await GenerarSlugUnicoAsync(nombrePublico, ct),
                Biografia = string.IsNullOrWhiteSpace(biografia) ? null : biografia.Trim(),
                Estado = EstadoAsesor.Pendiente
            };

            _db.PerfilesAsesor.Add(perfil);
            await _db.SaveChangesAsync(ct);

            return Resultado<int>.Ok(perfil.Id);
        }

        public async Task<Resultado> AprobarAsync(int perfilId, CancellationToken ct = default)
        {
            var perfil = await _db.PerfilesAsesor.FirstOrDefaultAsync(p => p.Id == perfilId, ct);
            if (perfil is null)
                return Resultado.Falla("El perfil no existe.");

            if (perfil.Estado != EstadoAsesor.Aprobado)
            {
                perfil.Estado = EstadoAsesor.Aprobado;
                await _db.SaveChangesAsync(ct);
            }

            // Se asigna siempre: si falló la primera vez, reintentar aprobar lo corrige
            var rolAsignado = await _roles.AsignarAsesorAsync(perfil.UsuarioId);
            return rolAsignado
                ? Resultado.Ok()
                : Resultado.Falla("El perfil se aprobó, pero no se pudo asignar el rol. Intenta de nuevo.");
        }

        public async Task<Resultado> SuspenderAsync(int perfilId, CancellationToken ct = default)
        {
            var perfil = await _db.PerfilesAsesor.FirstOrDefaultAsync(p => p.Id == perfilId, ct);
            if (perfil is null)
                return Resultado.Falla("El perfil no existe.");

            perfil.Estado = EstadoAsesor.Suspendido;
            await _db.SaveChangesAsync(ct);

            var rolQuitado = await _roles.QuitarAsesorAsync(perfil.UsuarioId);
            return rolQuitado
                ? Resultado.Ok()
                : Resultado.Falla("El perfil se suspendió, pero no se pudo quitar el rol. Intenta de nuevo.");
        }

        private async Task<string> GenerarSlugUnicoAsync(string nombre, CancellationToken ct)
        {
            var baseSlug = SlugHelper.Generar(nombre);
            if (baseSlug.Length > 80) baseSlug = baseSlug[..80].TrimEnd('-');   // deja espacio para el sufijo

            var candidato = baseSlug;
            var n = 2;
            while (await _db.PerfilesAsesor.AnyAsync(p => p.Slug == candidato, ct))
            {
                candidato = $"{baseSlug}-{n}";
                n++;
            }
            return candidato;
        }
    }
}
