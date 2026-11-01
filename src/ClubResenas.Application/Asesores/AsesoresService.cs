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
