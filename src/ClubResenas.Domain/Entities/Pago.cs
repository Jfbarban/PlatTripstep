using ClubResenas.Domain.Enums;

namespace ClubResenas.Domain.Entities
{
    public class Pago
    {
        public int Id { get; set; }
        public int SuscripcionId { get; set; }
        public decimal Monto { get; set; }
        public string Moneda { get; set; } = "MXN";
        public EstadoPago Estado { get; set; } = EstadoPago.Pendiente;
        public string? ReferenciaProveedor { get; set; }       // id de Stripe / Mercado Pago
        public DateTime Fecha { get; set; } = DateTime.UtcNow;

        public Suscripcion Suscripcion { get; set; } = default!;
    }
}
