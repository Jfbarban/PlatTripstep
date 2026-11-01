using ClubResenas.Application.Abstractions;
using ClubResenas.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubResenas.Application.Predicciones
{
    public class AccesoPrediccionesService : IAccesoPrediccionesService
    {
        private readonly IAppDbContext _db;
        private readonly TimeProvider _reloj;

        public AccesoPrediccionesService(IAppDbContext db, TimeProvider reloj)
        {
            _db = db;
            _reloj = reloj;
        }

        public async Task<ResultadoAcceso> VerificarAsync(
            int prediccionId, string? usuarioId, bool esAdministrador, CancellationToken ct = default)
        {
            var prediccion = await _db.Predicciones
                .AsNoTracking()
                .Where(r => r.Id == prediccionId)
                .Select(r => new
                {
                    r.PerfilAsesorId,
                    r.EsGratuita,
                    r.Publicada,
                    AutorId = r.PerfilAsesor.UsuarioId
                })
                .FirstOrDefaultAsync(ct);

            if (prediccion is null)
                return new(MotivoAcceso.PrediccionNoEncontrada);

            // El autor y el administrador ven todo, incluso borradores
            if (esAdministrador)
                return new(MotivoAcceso.EsAdministrador);

            if (usuarioId is not null && usuarioId == prediccion.AutorId)
                return new(MotivoAcceso.EsAutor);

            // Los borradores no existen para el resto del mundo
            if (!prediccion.Publicada)
                return new(MotivoAcceso.PrediccionNoEncontrada);

            if (prediccion.EsGratuita)
                return new(MotivoAcceso.Gratuita);

            if (usuarioId is null)
                return new(MotivoAcceso.RequiereSuscripcion);

            var ahora = _reloj.GetUtcNow().UtcDateTime;

            var tieneSuscripcion = await _db.Suscripciones.AnyAsync(s =>
                s.SuscriptorId == usuarioId &&
                s.PerfilAsesorId == prediccion.PerfilAsesorId &&
                (s.Estado == EstadoSuscripcion.Activa || s.Estado == EstadoSuscripcion.Cancelada) &&
                s.FechaVencimiento > ahora, ct);

            return new(tieneSuscripcion
                ? MotivoAcceso.SuscripcionActiva
                : MotivoAcceso.RequiereSuscripcion);
        }
    }
}
