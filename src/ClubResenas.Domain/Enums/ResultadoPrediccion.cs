namespace ClubResenas.Domain.Enums;

public enum ResultadoPrediccion
{
    Pendiente = 1,
    Ganada = 2,
    Perdida = 3,
    Nula = 4,       // devolución o partido suspendido: ni gana ni pierde
    Anulada = 5     // retirada por el asesor antes del evento
}