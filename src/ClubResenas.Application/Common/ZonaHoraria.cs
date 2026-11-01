namespace ClubResenas.Application.Common;

public class ZonaHoraria
{
    private readonly TimeZoneInfo _zona;

    public ZonaHoraria(string? idZona)
    {
        var id = string.IsNullOrWhiteSpace(idZona) ? "America/Mexico_City" : idZona;

        try
        {
            _zona = TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            _zona = TimeZoneInfo.Local;   // si el nombre no existe, no se cae la aplicación
        }
    }

    public DateTime ALocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _zona);

    public DateTime AUtc(DateTime local)
    {
        var sinZona = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);

        // En un cambio de horario hay horas que no existen: se avanza una hora
        if (_zona.IsInvalidTime(sinZona))
            sinZona = sinZona.AddHours(1);

        return TimeZoneInfo.ConvertTimeToUtc(sinZona, _zona);
    }
}