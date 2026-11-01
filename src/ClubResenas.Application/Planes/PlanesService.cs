using ClubResenas.Application.Abstractions;
using ClubResenas.Application.Common;
using ClubResenas.Domain.Entities;
using ClubResenas.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubResenas.Application.Planes
{
    public class PlanesService : IPlanesService
    {
        // Los proveedores de pago suelen exigir un monto mínimo; ajústalo cuando elijamos uno
        private const decimal PrecioMinimo = 10m;
        private const decimal PrecioMaximo = 100_000m;

        private readonly IAppDbContext _db;

        public PlanesService(IAppDbContext db) => _db = db;

        public async Task<Resultado<int>> CrearAsync(string usuarioId, string nombre, string? descripcion,
            decimal precio, PeriodicidadPlan periodicidad, CancellationToken ct = default)
        {
            var error = ValidarDatos(nombre, descripcion, precio);
            if (error is not null) return Resultado<int>.Falla(error);

            if (!Enum.IsDefined(periodicidad))
                return Resultado<int>.Falla("La periodicidad no es válida.");

            var perfil = await _db.PerfilesAsesor.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);
            if (perfil is null)
                return Resultado<int>.Falla("Primero debes crear tu perfil de asesor.");
            if (perfil.Estado != EstadoAsesor.Aprobado)
                return Resultado<int>.Falla("Tu perfil de asesor aún no está aprobado o está suspendido.");

            var plan = new Plan
            {
                PerfilAsesorId = perfil.Id,
                Nombre = nombre.Trim(),
                Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
                Precio = decimal.Round(precio, 2),
                Periodicidad = periodicidad,
                Activo = true
            };

            _db.Planes.Add(plan);
            await _db.SaveChangesAsync(ct);
            return Resultado<int>.Ok(plan.Id);
        }

        public async Task<Resultado> EditarAsync(string usuarioId, int planId, string nombre,
            string? descripcion, decimal precio, CancellationToken ct = default)
        {
            var error = ValidarDatos(nombre, descripcion, precio);
            if (error is not null) return Resultado.Falla(error);

            var (plan, errorPlan) = await ObtenerPlanPropioAsync(usuarioId, planId, ct);
            if (plan is null) return Resultado.Falla(errorPlan!);

            plan.Nombre = nombre.Trim();
            plan.Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
            plan.Precio = decimal.Round(precio, 2);

            await _db.SaveChangesAsync(ct);
            return Resultado.Ok();
        }

        public async Task<Resultado> EstablecerActivoAsync(string usuarioId, int planId, bool activo,
            CancellationToken ct = default)
        {
            var (plan, error) = await ObtenerPlanPropioAsync(usuarioId, planId, ct);
            if (plan is null) return Resultado.Falla(error!);

            plan.Activo = activo;
            await _db.SaveChangesAsync(ct);
            return Resultado.Ok();
        }

        public async Task<Resultado> EliminarAsync(string usuarioId, int planId, CancellationToken ct = default)
        {
            var (plan, error) = await ObtenerPlanPropioAsync(usuarioId, planId, ct);
            if (plan is null) return Resultado.Falla(error!);

            var tuvoSuscripciones = await _db.Suscripciones.AnyAsync(s => s.PlanId == planId, ct);
            if (tuvoSuscripciones)
                return Resultado.Falla("Este plan tiene suscripciones; desactívalo en lugar de eliminarlo.");

            _db.Planes.Remove(plan);
            await _db.SaveChangesAsync(ct);
            return Resultado.Ok();
        }

        public async Task<List<PlanDto>> ListarPublicosAsync(string slugAsesor, CancellationToken ct = default)
        {
            var planes = await _db.Planes
                .AsNoTracking()
                .Where(p => p.Activo
                         && p.PerfilAsesor.Slug == slugAsesor
                         && p.PerfilAsesor.Estado == EstadoAsesor.Aprobado)
                .ToListAsync(ct);

            // Se ordena en memoria: SQLite no permite ORDER BY sobre decimal (SQL Server sí)
            return planes.OrderBy(p => p.Precio).Select(ADto).ToList();
        }

        public async Task<List<PlanDto>> ListarMisPlanesAsync(string usuarioId, CancellationToken ct = default)
        {
            var planes = await _db.Planes
                .AsNoTracking()
                .Where(p => p.PerfilAsesor.UsuarioId == usuarioId)
                .ToListAsync(ct);

            return planes.OrderBy(p => p.Precio).Select(ADto).ToList();
        }

        // ---------- auxiliares ----------

        private static string? ValidarDatos(string nombre, string? descripcion, decimal precio)
        {
            nombre = nombre?.Trim() ?? "";
            if (nombre.Length is < 3 or > 100)
                return "El nombre del plan debe tener entre 3 y 100 caracteres.";
            if (descripcion?.Length > 500)
                return "La descripción no puede pasar de 500 caracteres.";
            if (precio < PrecioMinimo || precio > PrecioMaximo)
                return $"El precio debe estar entre {PrecioMinimo:0.##} y {PrecioMaximo:0.##}.";
            return null;
        }

        private async Task<(Plan? Plan, string? Error)> ObtenerPlanPropioAsync(
            string usuarioId, int planId, CancellationToken ct)
        {
            var plan = await _db.Planes
                .Include(p => p.PerfilAsesor)
                .FirstOrDefaultAsync(p => p.Id == planId && p.PerfilAsesor.UsuarioId == usuarioId, ct);

            // Mismo mensaje si no existe o es ajeno: no revelamos qué ids existen
            if (plan is null)
                return (null, "El plan no existe o no te pertenece.");

            if (plan.PerfilAsesor.Estado != EstadoAsesor.Aprobado)
                return (null, "Tu perfil de asesor no está activo.");

            return (plan, null);
        }

        private static PlanDto ADto(Plan p) =>
            new(p.Id, p.Nombre, p.Descripcion, p.Precio, p.Moneda, p.Periodicidad, p.Activo);
    }
}
