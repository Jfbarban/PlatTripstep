using ClubResenas.Application.Abstractions;
using ClubResenas.Application.Common;
using ClubResenas.Domain.Entities;
using ClubResenas.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubResenas.Application.Suscripciones
{
    public class SuscripcionesService : ISuscripcionesService
    {
        private readonly IAppDbContext _db;
        private readonly TimeProvider _reloj;

        private const int HorasParaAbandonarPendiente = 24;

        public SuscripcionesService(IAppDbContext db, TimeProvider reloj)
        {
            _db = db;
            _reloj = reloj;
        }

        public async Task<Resultado> RenovarAsync(
    int suscripcionId, string referenciaProveedor, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(referenciaProveedor))
                return Resultado.Falla("Se requiere la referencia del pago del proveedor.");

            var suscripcion = await _db.Suscripciones
                .Include(s => s.Plan)
                .Include(s => s.Pagos)
                .FirstOrDefaultAsync(s => s.Id == suscripcionId, ct);

            if (suscripcion is null)
                return Resultado.Falla("La suscripción no existe.");

            // El proveedor puede avisar dos veces del mismo cobro: no se registra doble
            var yaRegistrado = suscripcion.Pagos.Any(p =>
                p.ReferenciaProveedor == referenciaProveedor && p.Estado == EstadoPago.Confirmado);
            if (yaRegistrado)
                return Resultado.Ok();

            if (suscripcion.Estado != EstadoSuscripcion.Activa)
                return Resultado.Falla(
                    "Solo las suscripciones activas se renuevan. Si está cancelada o vencida, el usuario debe suscribirse de nuevo.");

            var ahora = _reloj.GetUtcNow().UtcDateTime;

            // Si aún no vence, el nuevo periodo se suma al final del actual; si ya venció, cuenta desde ahora
            var baseFecha = suscripcion.FechaVencimiento > ahora ? suscripcion.FechaVencimiento : ahora;

            // Se conserva el precio con el que se suscribió
            var ultimoPago = suscripcion.Pagos
                .Where(p => p.Estado == EstadoPago.Confirmado)
                .OrderByDescending(p => p.Fecha)
                .FirstOrDefault();

            suscripcion.Pagos.Add(new Pago
            {
                Monto = ultimoPago?.Monto ?? suscripcion.Plan.Precio,
                Moneda = ultimoPago?.Moneda ?? suscripcion.Plan.Moneda,
                Estado = EstadoPago.Confirmado,
                ReferenciaProveedor = referenciaProveedor,
                Fecha = ahora
            });

            suscripcion.FechaVencimiento = CalcularVencimiento(baseFecha, suscripcion.Plan.Periodicidad);

            await _db.SaveChangesAsync(ct);
            return Resultado.Ok();
        }

        public async Task<Resultado<int>> SuscribirseAsync(
            string usuarioId, int planId, CancellationToken ct = default)
        {
            var plan = await _db.Planes
                .Include(p => p.PerfilAsesor)
                .FirstOrDefaultAsync(p => p.Id == planId, ct);

            if (plan is null || !plan.Activo || plan.PerfilAsesor.Estado != EstadoAsesor.Aprobado)
                return Resultado<int>.Falla("Este plan no está disponible.");

            if (plan.PerfilAsesor.UsuarioId == usuarioId)
                return Resultado<int>.Falla("No puedes suscribirte a tu propio perfil.");

            var ahora = _reloj.GetUtcNow().UtcDateTime;

            var existentes = await _db.Suscripciones
                .Include(s => s.Pagos)
                .Where(s => s.SuscriptorId == usuarioId && s.PerfilAsesorId == plan.PerfilAsesorId)
                .ToListAsync(ct);

            // Regla: una suscripción por asesor
            var vigente = existentes.FirstOrDefault(s => s.DaAccesoEn(ahora));
            if (vigente is not null)
            {
                return Resultado<int>.Falla(vigente.Estado == EstadoSuscripcion.Cancelada
                    ? $"Tu suscripción está cancelada pero sigue vigente hasta el {vigente.FechaVencimiento:dd/MM/yyyy}. Podrás volver a suscribirte cuando termine."
                    : "Ya tienes una suscripción activa con este asesor.");
            }

            // Los intentos anteriores que nunca se pagaron se descartan
            foreach (var abandonada in existentes.Where(s => s.Estado == EstadoSuscripcion.Pendiente))
            {
                abandonada.Estado = EstadoSuscripcion.Vencida;
                foreach (var pago in abandonada.Pagos.Where(p => p.Estado == EstadoPago.Pendiente))
                    pago.Estado = EstadoPago.Fallido;
            }

            var suscripcion = new Suscripcion
            {
                SuscriptorId = usuarioId,
                PlanId = plan.Id,
                PerfilAsesorId = plan.PerfilAsesorId,
                Estado = EstadoSuscripcion.Pendiente,
                FechaInicio = ahora,
                FechaVencimiento = ahora        // se calcula al confirmarse el pago
            };

            var nuevoPago = new Pago
            {
                Monto = plan.Precio,            // el precio queda "congelado" en el pago
                Moneda = plan.Moneda,
                Estado = EstadoPago.Pendiente,
                Fecha = ahora
            };
            suscripcion.Pagos.Add(nuevoPago);

            _db.Suscripciones.Add(suscripcion);
            await _db.SaveChangesAsync(ct);

            return Resultado<int>.Ok(nuevoPago.Id);
        }

        public async Task<Resultado> ConfirmarPagoAsync(
            int pagoId, string? referenciaProveedor, CancellationToken ct = default)
        {
            var pago = await _db.Pagos
                .Include(p => p.Suscripcion).ThenInclude(s => s.Plan)
                .FirstOrDefaultAsync(p => p.Id == pagoId, ct);

            if (pago is null)
                return Resultado.Falla("El pago no existe.");

            // Los webhooks pueden llegar repetidos: confirmar dos veces no debe hacer nada la segunda
            if (pago.Estado == EstadoPago.Confirmado)
                return Resultado.Ok();

            if (pago.Estado != EstadoPago.Pendiente)
                return Resultado.Falla("Este pago ya no se puede confirmar.");

            var suscripcion = pago.Suscripcion;
            if (suscripcion.Estado != EstadoSuscripcion.Pendiente)
                return Resultado.Falla("La suscripción ya no está pendiente de pago.");

            var ahora = _reloj.GetUtcNow().UtcDateTime;

            pago.Estado = EstadoPago.Confirmado;
            pago.ReferenciaProveedor = referenciaProveedor;
            pago.Fecha = ahora;

            suscripcion.Estado = EstadoSuscripcion.Activa;
            suscripcion.FechaInicio = ahora;
            suscripcion.FechaVencimiento = CalcularVencimiento(ahora, suscripcion.Plan.Periodicidad);

            await _db.SaveChangesAsync(ct);
            return Resultado.Ok();
        }

        public async Task<Resultado> RegistrarPagoFallidoAsync(int pagoId, CancellationToken ct = default)
        {
            var pago = await _db.Pagos.FirstOrDefaultAsync(p => p.Id == pagoId, ct);
            if (pago is null)
                return Resultado.Falla("El pago no existe.");

            if (pago.Estado == EstadoPago.Fallido)
                return Resultado.Ok();

            if (pago.Estado != EstadoPago.Pendiente)
                return Resultado.Falla("Este pago ya no está pendiente.");

            pago.Estado = EstadoPago.Fallido;
            await _db.SaveChangesAsync(ct);
            return Resultado.Ok();
        }

        public async Task<Resultado> CancelarAsync(
            string usuarioId, int suscripcionId, CancellationToken ct = default)
        {
            var suscripcion = await _db.Suscripciones
                .FirstOrDefaultAsync(s => s.Id == suscripcionId && s.SuscriptorId == usuarioId, ct);

            if (suscripcion is null)
                return Resultado.Falla("La suscripción no existe.");

            if (suscripcion.Estado == EstadoSuscripcion.Cancelada)
                return Resultado.Ok();

            if (suscripcion.Estado != EstadoSuscripcion.Activa)
                return Resultado.Falla("Solo se pueden cancelar suscripciones activas.");

            suscripcion.Estado = EstadoSuscripcion.Cancelada;
            suscripcion.FechaCancelacion = _reloj.GetUtcNow().UtcDateTime;
            // FechaVencimiento no cambia: el acceso continúa hasta ahí

            await _db.SaveChangesAsync(ct);
            return Resultado.Ok();
        }

        public async Task<List<SuscripcionDto>> ListarMisSuscripcionesAsync(
            string usuarioId, CancellationToken ct = default)
        {
            var ahora = _reloj.GetUtcNow().UtcDateTime;

            // Solo suscripciones que alguna vez se pagaron (se ocultan los intentos abandonados)
            var suscripciones = await _db.Suscripciones
                .AsNoTracking()
                .Include(s => s.Plan)
                .Include(s => s.PerfilAsesor)
                .Where(s => s.SuscriptorId == usuarioId
                         && s.Pagos.Any(p => p.Estado == EstadoPago.Confirmado))
                .ToListAsync(ct);

            return suscripciones
                .OrderByDescending(s => s.FechaInicio)
                .Select(s => new SuscripcionDto(
                    s.Id, s.PerfilAsesor.NombrePublico, s.PerfilAsesor.Slug,
                    s.Plan.Nombre, s.Estado, s.FechaVencimiento, s.DaAccesoEn(ahora)))
                .ToList();
        }

        public async Task<Resultado> RenovarAsync(
    int suscripcionId, decimal monto, string referenciaProveedor, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(referenciaProveedor))
                return Resultado.Falla("Falta la referencia del proveedor de pago.");
            if (monto <= 0)
                return Resultado.Falla("El monto debe ser mayor a cero.");

            var suscripcion = await _db.Suscripciones
                .Include(s => s.Plan)
                .Include(s => s.Pagos)
                .FirstOrDefaultAsync(s => s.Id == suscripcionId, ct);

            if (suscripcion is null)
                return Resultado.Falla("La suscripción no existe.");

            // Aviso repetido del proveedor: ya se aplicó, no hacemos nada
            if (suscripcion.Pagos.Any(p => p.ReferenciaProveedor == referenciaProveedor
                                        && p.Estado == EstadoPago.Confirmado))
                return Resultado.Ok();

            if (suscripcion.Estado == EstadoSuscripcion.Cancelada)
                return Resultado.Falla("La suscripción está cancelada y no se renueva.");
            if (suscripcion.Estado != EstadoSuscripcion.Activa)
                return Resultado.Falla("Solo se pueden renovar suscripciones activas.");

            var ahora = _reloj.GetUtcNow().UtcDateTime;

            // A tiempo: continúa donde terminaba. Tarde: empieza desde ahora.
            var desde = suscripcion.FechaVencimiento > ahora ? suscripcion.FechaVencimiento : ahora;

            suscripcion.Pagos.Add(new Pago
            {
                Monto = decimal.Round(monto, 2),
                Moneda = suscripcion.Plan.Moneda,
                Estado = EstadoPago.Confirmado,
                ReferenciaProveedor = referenciaProveedor,
                Fecha = ahora
            });
            suscripcion.FechaVencimiento = CalcularVencimiento(desde, suscripcion.Plan.Periodicidad);

            await _db.SaveChangesAsync(ct);
            return Resultado.Ok();
        }

        public async Task<Resultado> RegistrarRenovacionFallidaAsync(
            int suscripcionId, string? referenciaProveedor, CancellationToken ct = default)
        {
            var suscripcion = await _db.Suscripciones
                .Include(s => s.Plan)
                .Include(s => s.Pagos)
                .FirstOrDefaultAsync(s => s.Id == suscripcionId, ct);

            if (suscripcion is null)
                return Resultado.Falla("La suscripción no existe.");
            if (suscripcion.Estado != EstadoSuscripcion.Activa)
                return Resultado.Falla("La suscripción no está activa.");

            if (!string.IsNullOrWhiteSpace(referenciaProveedor) &&
                suscripcion.Pagos.Any(p => p.ReferenciaProveedor == referenciaProveedor
                                        && p.Estado == EstadoPago.Fallido))
                return Resultado.Ok();

            // Solo se deja constancia. El usuario conserva el acceso hasta el fin del periodo ya pagado.
            suscripcion.Pagos.Add(new Pago
            {
                Monto = suscripcion.Plan.Precio,
                Moneda = suscripcion.Plan.Moneda,
                Estado = EstadoPago.Fallido,
                ReferenciaProveedor = referenciaProveedor,
                Fecha = _reloj.GetUtcNow().UtcDateTime
            });

            await _db.SaveChangesAsync(ct);
            return Resultado.Ok();
        }

        public async Task<int> MarcarVencidasAsync(TimeSpan gracia, CancellationToken ct = default)
        {
            var ahora = _reloj.GetUtcNow().UtcDateTime;
            var limiteVencimiento = ahora - gracia;
            var limitePendientes = ahora.AddHours(-HorasParaAbandonarPendiente);

            // 1) Suscripciones pagadas cuyo periodo terminó hace más que la gracia
            var porVencer = await _db.Suscripciones
                .Where(s => (s.Estado == EstadoSuscripcion.Activa || s.Estado == EstadoSuscripcion.Cancelada)
                         && s.FechaVencimiento < limiteVencimiento)
                .ToListAsync(ct);

            foreach (var s in porVencer)
                s.Estado = EstadoSuscripcion.Vencida;

            // 2) Intentos de suscripción que nunca se pagaron
            var abandonadas = await _db.Suscripciones
                .Include(s => s.Pagos)
                .Where(s => s.Estado == EstadoSuscripcion.Pendiente && s.FechaInicio < limitePendientes)
                .ToListAsync(ct);

            foreach (var s in abandonadas)
            {
                s.Estado = EstadoSuscripcion.Vencida;
                foreach (var pago in s.Pagos.Where(p => p.Estado == EstadoPago.Pendiente))
                    pago.Estado = EstadoPago.Fallido;
            }

            var total = porVencer.Count + abandonadas.Count;
            if (total > 0)
                await _db.SaveChangesAsync(ct);

            return total;
        }

        private static DateTime CalcularVencimiento(DateTime inicio, PeriodicidadPlan periodicidad) =>
            periodicidad switch
            {
                PeriodicidadPlan.Mensual => inicio.AddMonths(1),
                PeriodicidadPlan.Trimestral => inicio.AddMonths(3),
                PeriodicidadPlan.Anual => inicio.AddYears(1),
                _ => throw new ArgumentOutOfRangeException(nameof(periodicidad))
            };
    }
}
