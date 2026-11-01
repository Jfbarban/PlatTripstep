using ClubResenas.Application.Abstractions;
using ClubResenas.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubResenas.Application.Suscripciones;

public record ResumenMantenimiento(int SuscripcionesVencidas, int IntentosDescartados);

public class MantenimientoSuscripciones : IMantenimientoSuscripciones
{
    public const int DiasDeGracia = 3;
    public const int HorasMaximasPendiente = 24;

    private readonly IAppDbContext _db;
    private readonly TimeProvider _reloj;

    public MantenimientoSuscripciones(IAppDbContext db, TimeProvider reloj)
    {
        _db = db;
        _reloj = reloj;
    }

    public async Task<ResumenMantenimiento> EjecutarAsync(CancellationToken ct = default)
    {
        var ahora = _reloj.GetUtcNow().UtcDateTime;
        var finDeGracia = ahora.AddDays(-DiasDeGracia);
        var limitePendiente = ahora.AddHours(-HorasMaximasPendiente);

        // 1. Canceladas que llegaron a su fecha, y activas que agotaron la gracia sin cobro
        var porVencer = await _db.Suscripciones
            .Where(s => (s.Estado == EstadoSuscripcion.Cancelada && s.FechaVencimiento <= ahora)
                     || (s.Estado == EstadoSuscripcion.Activa && s.FechaVencimiento < finDeGracia))
            .ToListAsync(ct);

        foreach (var s in porVencer)
            s.Estado = EstadoSuscripcion.Vencida;

        // 2. Intentos de suscripción que nunca se pagaron
        var abandonadas = await _db.Suscripciones
            .Include(s => s.Pagos)
            .Where(s => s.Estado == EstadoSuscripcion.Pendiente && s.FechaInicio < limitePendiente)
            .ToListAsync(ct);

        foreach (var s in abandonadas)
        {
            s.Estado = EstadoSuscripcion.Vencida;
            foreach (var pago in s.Pagos.Where(p => p.Estado == EstadoPago.Pendiente))
                pago.Estado = EstadoPago.Fallido;
        }

        await _db.SaveChangesAsync(ct);
        return new ResumenMantenimiento(porVencer.Count, abandonadas.Count);
    }
}