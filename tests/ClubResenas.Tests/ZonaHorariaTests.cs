using ClubResenas.Application.Common;

namespace ClubResenas.Tests;

public class ZonaHorariaTests
{
    private readonly ZonaHoraria _zona = new("America/Mexico_City");

    [Fact]
    public void AUtc_ConvierteLaHoraLocalDeCiudadDeMexico()
    {
        var local = new DateTime(2026, 11, 2, 20, 0, 0);

        Assert.Equal(new DateTime(2026, 11, 3, 2, 0, 0), _zona.AUtc(local));   // UTC-6
    }

    [Fact]
    public void ALocal_EsLaOperacionInversa()
    {
        var utc = new DateTime(2026, 11, 3, 2, 0, 0, DateTimeKind.Utc);

        Assert.Equal(new DateTime(2026, 11, 2, 20, 0, 0), _zona.ALocal(utc));
    }

    [Fact]
    public void UnaZonaInexistente_NoRompe_YLaConversionEsReversible()
    {
        var zona = new ZonaHoraria("Zona/Inventada");
        var utc = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        Assert.Equal(utc, zona.AUtc(zona.ALocal(utc)));
    }
}