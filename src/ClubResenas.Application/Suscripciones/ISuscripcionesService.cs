using ClubResenas.Application.Common;
using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Application.Suscripciones
{
    public interface ISuscripcionesService
    {
        /// <summary>Inicia la suscripción. Devuelve el id del pago pendiente.</summary>
        Task<Resultado<int>> SuscribirseAsync(string usuarioId, int planId, CancellationToken ct = default);

        /// <summary>Se llama al confirmarse el cobro (hoy simulado, luego desde el webhook).</summary>
        Task<Resultado> ConfirmarPagoAsync(int pagoId, string? referenciaProveedor, CancellationToken ct = default);

        Task<Resultado> RegistrarPagoFallidoAsync(int pagoId, CancellationToken ct = default);

        Task<Resultado> CancelarAsync(string usuarioId, int suscripcionId, CancellationToken ct = default);

        Task<List<SuscripcionDto>> ListarMisSuscripcionesAsync(string usuarioId, CancellationToken ct = default);

        /// <summary>Cobro recurrente exitoso (webhook). Extiende la suscripción un periodo.</summary>
        Task<Resultado> RenovarAsync(int suscripcionId, decimal monto, string referenciaProveedor,
            CancellationToken ct = default);

        /// <summary>Cobro recurrente fallido (webhook). Solo deja constancia del pago fallido.</summary>
        Task<Resultado> RegistrarRenovacionFallidaAsync(int suscripcionId, string? referenciaProveedor,
            CancellationToken ct = default);

        /// <summary>Marca como vencidas las suscripciones cuya fecha ya pasó (más la gracia)
        /// y descarta los intentos de pago abandonados. Devuelve cuántas modificó.</summary>
        Task<int> MarcarVencidasAsync(TimeSpan gracia, CancellationToken ct = default);

        /// <summary>Se llama cuando el proveedor confirma el cobro de un nuevo periodo.</summary>
        Task<Resultado> RenovarAsync(int suscripcionId, string referenciaProveedor, CancellationToken ct = default);
    }
}
