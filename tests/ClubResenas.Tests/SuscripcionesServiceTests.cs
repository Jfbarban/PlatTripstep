using ClubResenas.Application.Suscripciones;
using ClubResenas.Domain.Entities;
using ClubResenas.Domain.Enums;
using ClubResenas.Infrastructure.Identity;
using ClubResenas.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace ClubResenas.Tests;

public class SuscripcionesServiceTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly AppDbContext _db;
    private readonly FakeTimeProvider _reloj = new(new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly SuscripcionesService _servicio;

    private readonly MantenimientoSuscripciones _mantenimiento;

    // u1: asesor (perfil 1). Plan 1: mensual, Plan 2: anual, Plan 3: mensual desactivado.
    // u3 y u4: suscriptores.
    public SuscripcionesServiceTests()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        _conexion.Open();

        var opciones = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options;
        _db = new AppDbContext(opciones);
        _db.Database.EnsureCreated();

        _db.Users.AddRange(
            new ApplicationUser { Id = "u1", UserName = "uno" },
            new ApplicationUser { Id = "u3", UserName = "tres" },
            new ApplicationUser { Id = "u4", UserName = "cuatro" });
        _db.PerfilesAsesor.Add(new PerfilAsesor
        {
            Id = 1,
            UsuarioId = "u1",
            NombrePublico = "Uno",
            Slug = "uno",
            Estado = EstadoAsesor.Aprobado
        });
        _db.Planes.AddRange(
            new Plan { Id = 1, PerfilAsesorId = 1, Nombre = "Mensual", Precio = 50, Periodicidad = PeriodicidadPlan.Mensual },
            new Plan { Id = 2, PerfilAsesorId = 1, Nombre = "Anual", Precio = 400, Periodicidad = PeriodicidadPlan.Anual },
            new Plan { Id = 3, PerfilAsesorId = 1, Nombre = "Viejo", Precio = 30, Activo = false });
        _db.SaveChanges();

        _servicio = new SuscripcionesService(_db, _reloj);

        _mantenimiento = new MantenimientoSuscripciones(_db, _reloj);
    }

    private async Task<(int SuscripcionId, int PagoId)> SuscribirYPagar(string usuario = "u3", int planId = 1)
    {
        var r = await _servicio.SuscribirseAsync(usuario, planId);
        Assert.True(r.Exito, r.Error);

        var c = await _servicio.ConfirmarPagoAsync(r.Valor, "ref-1");
        Assert.True(c.Exito, c.Error);

        var pago = await _db.Pagos.SingleAsync(p => p.Id == r.Valor);
        return (pago.SuscripcionId, pago.Id);
    }

    [Fact]
    public async Task Suscribirse_CreaSuscripcionYPagoPendientes_SinDarAcceso()
    {
        var r = await _servicio.SuscribirseAsync("u3", 1);

        Assert.True(r.Exito);
        var pago = await _db.Pagos.Include(p => p.Suscripcion).SingleAsync();
        Assert.Equal(EstadoPago.Pendiente, pago.Estado);
        Assert.Equal(50m, pago.Monto);
        Assert.Equal(EstadoSuscripcion.Pendiente, pago.Suscripcion.Estado);
        Assert.False(pago.Suscripcion.DaAccesoEn(_reloj.GetUtcNow().UtcDateTime));
    }

    [Theory]
    [InlineData(1, 1)]    // plan mensual → vence en 1 mes
    [InlineData(2, 12)]   // plan anual → vence en 12 meses
    public async Task ConfirmarPago_ActivaYCalculaVencimiento(int planId, int meses)
    {
        var inicio = _reloj.GetUtcNow().UtcDateTime;

        var (suscripcionId, _) = await SuscribirYPagar("u3", planId);

        var s = await _db.Suscripciones.SingleAsync(x => x.Id == suscripcionId);
        Assert.Equal(EstadoSuscripcion.Activa, s.Estado);
        Assert.Equal(inicio.AddMonths(meses), s.FechaVencimiento);
    }

    [Fact]
    public async Task ConfirmarPago_Repetido_NoExtiendeLaSuscripcion()
    {
        var (_, pagoId) = await SuscribirYPagar();
        var vencimiento = (await _db.Suscripciones.SingleAsync()).FechaVencimiento;

        _reloj.Advance(TimeSpan.FromDays(5));
        var otra = await _servicio.ConfirmarPagoAsync(pagoId, "ref-1");

        Assert.True(otra.Exito);
        Assert.Equal(vencimiento, (await _db.Suscripciones.SingleAsync()).FechaVencimiento);
    }

    [Fact]
    public async Task SuscripcionActiva_ImpideSuscribirseOtraVez_AunConOtroPlan()
    {
        await SuscribirYPagar("u3", 1);

        var r = await _servicio.SuscribirseAsync("u3", 2);

        Assert.False(r.Exito);
    }

    [Fact]
    public async Task SuscripcionCancelada_ImpideSuscribirseHastaQueVence()
    {
        var (suscripcionId, _) = await SuscribirYPagar();
        await _servicio.CancelarAsync("u3", suscripcionId);

        Assert.False((await _servicio.SuscribirseAsync("u3", 1)).Exito);

        _reloj.Advance(TimeSpan.FromDays(32));   // ya pasó el mes pagado

        Assert.True((await _servicio.SuscribirseAsync("u3", 1)).Exito);
    }

    [Fact]
    public async Task PlanDesactivado_NoSePuedeContratar()
    {
        var r = await _servicio.SuscribirseAsync("u3", 3);
        Assert.False(r.Exito);
    }

    [Fact]
    public async Task Asesor_NoPuedeSuscribirseASuPropioPerfil()
    {
        var r = await _servicio.SuscribirseAsync("u1", 1);
        Assert.False(r.Exito);
    }

    [Fact]
    public async Task Cancelar_MantieneElAccesoHastaElVencimiento()
    {
        var (suscripcionId, _) = await SuscribirYPagar();

        var r = await _servicio.CancelarAsync("u3", suscripcionId);
        Assert.True(r.Exito);

        var antes = (await _servicio.ListarMisSuscripcionesAsync("u3")).Single();
        Assert.Equal(EstadoSuscripcion.Cancelada, antes.Estado);
        Assert.True(antes.TieneAcceso);

        _reloj.Advance(TimeSpan.FromDays(32));

        var despues = (await _servicio.ListarMisSuscripcionesAsync("u3")).Single();
        Assert.False(despues.TieneAcceso);
    }

    [Fact]
    public async Task Cancelar_SuscripcionAjena_Falla()
    {
        var (suscripcionId, _) = await SuscribirYPagar("u3");

        var r = await _servicio.CancelarAsync("u4", suscripcionId);

        Assert.False(r.Exito);
        Assert.Equal(EstadoSuscripcion.Activa, (await _db.Suscripciones.SingleAsync()).Estado);
    }

    [Fact]
    public async Task PagoFallido_NoActiva_YSePuedeReintentar()
    {
        var primero = await _servicio.SuscribirseAsync("u3", 1);
        await _servicio.RegistrarPagoFallidoAsync(primero.Valor);

        Assert.Equal(EstadoPago.Fallido, (await _db.Pagos.SingleAsync()).Estado);

        var segundo = await _servicio.SuscribirseAsync("u3", 1);
        Assert.True(segundo.Exito);

        var intentoViejo = await _db.Pagos.Include(p => p.Suscripcion)
            .SingleAsync(p => p.Id == primero.Valor);
        Assert.Equal(EstadoSuscripcion.Vencida, intentoViejo.Suscripcion.Estado);
    }

    // ---------- Renovación ----------

    [Fact]
    public async Task Renovar_ExtiendeDesdeElVencimientoActual_SinPerderDias()
    {
        var (suscripcionId, _) = await SuscribirYPagar();
        var vencimientoOriginal = (await _db.Suscripciones.SingleAsync()).FechaVencimiento;

        _reloj.Advance(TimeSpan.FromDays(29));   // todavía no vence
        var r = await _servicio.RenovarAsync(suscripcionId, "ref-renovacion-1");

        Assert.True(r.Exito);
        var s = await _db.Suscripciones.SingleAsync();
        Assert.Equal(vencimientoOriginal.AddMonths(1), s.FechaVencimiento);
        Assert.Equal(2, await _db.Pagos.CountAsync(p => p.Estado == EstadoPago.Confirmado));
    }

    [Fact]
    public async Task Renovar_ConLaMismaReferencia_NoCobraDosVeces()
    {
        var (suscripcionId, _) = await SuscribirYPagar();

        await _servicio.RenovarAsync(suscripcionId, "ref-renovacion-1");
        var vencimientoTrasPrimera = (await _db.Suscripciones.SingleAsync()).FechaVencimiento;

        var repetido = await _servicio.RenovarAsync(suscripcionId, "ref-renovacion-1");

        Assert.True(repetido.Exito);
        Assert.Equal(vencimientoTrasPrimera, (await _db.Suscripciones.SingleAsync()).FechaVencimiento);
        Assert.Equal(2, await _db.Pagos.CountAsync());   // el original + una sola renovación
    }

    [Fact]
    public async Task Renovar_DespuesDelVencimientoPeroEnGracia_CuentaDesdeAhora()
    {
        var (suscripcionId, _) = await SuscribirYPagar();

        _reloj.Advance(TimeSpan.FromDays(32));   // venció hace 2 días, aún dentro de la gracia
        var ahora = _reloj.GetUtcNow().UtcDateTime;

        var r = await _servicio.RenovarAsync(suscripcionId, "ref-tardia");

        Assert.True(r.Exito);
        Assert.Equal(ahora.AddMonths(1), (await _db.Suscripciones.SingleAsync()).FechaVencimiento);
    }

    [Fact]
    public async Task Renovar_SuscripcionCancelada_Falla()
    {
        var (suscripcionId, _) = await SuscribirYPagar();
        await _servicio.CancelarAsync("u3", suscripcionId);

        var r = await _servicio.RenovarAsync(suscripcionId, "ref-renovacion-1");

        Assert.False(r.Exito);
    }

    [Fact]
    public async Task Renovar_ConservaElPrecioOriginalAunqueElPlanSubaDePrecio()
    {
        var (suscripcionId, _) = await SuscribirYPagar();

        (await _db.Planes.SingleAsync(p => p.Id == 1)).Precio = 70;   // el asesor sube el precio
        await _db.SaveChangesAsync();

        await _servicio.RenovarAsync(suscripcionId, "ref-renovacion-1");

        var pagos = await _db.Pagos.ToListAsync();
        Assert.Equal(2, pagos.Count);
        Assert.All(pagos, p => Assert.Equal(50m, p.Monto));
    }

    [Fact]
    public async Task Renovar_SinReferencia_Falla()
    {
        var (suscripcionId, _) = await SuscribirYPagar();

        var r = await _servicio.RenovarAsync(suscripcionId, "  ");

        Assert.False(r.Exito);
    }

    // ---------- Mantenimiento automático ----------

    [Fact]
    public async Task Mantenimiento_CanceladaQueLlegoASuFecha_SeMarcaVencida()
    {
        var (suscripcionId, _) = await SuscribirYPagar();
        await _servicio.CancelarAsync("u3", suscripcionId);

        _reloj.Advance(TimeSpan.FromDays(32));
        var resumen = await _mantenimiento.EjecutarAsync();

        Assert.Equal(1, resumen.SuscripcionesVencidas);
        Assert.Equal(EstadoSuscripcion.Vencida, (await _db.Suscripciones.SingleAsync()).Estado);
    }

    [Fact]
    public async Task Mantenimiento_ActivaDentroDeLaGracia_NoSeToca()
    {
        await SuscribirYPagar();

        _reloj.Advance(TimeSpan.FromDays(32));   // venció hace 2 días; la gracia es de 3
        var resumen = await _mantenimiento.EjecutarAsync();

        Assert.Equal(0, resumen.SuscripcionesVencidas);
        Assert.Equal(EstadoSuscripcion.Activa, (await _db.Suscripciones.SingleAsync()).Estado);
    }

    [Fact]
    public async Task Mantenimiento_ActivaQueAgotoLaGracia_SeMarcaVencida_YYaNoSePuedeRenovar()
    {
        var (suscripcionId, _) = await SuscribirYPagar();

        _reloj.Advance(TimeSpan.FromDays(35));   // venció hace 5 días
        var resumen = await _mantenimiento.EjecutarAsync();

        Assert.Equal(1, resumen.SuscripcionesVencidas);
        Assert.Equal(EstadoSuscripcion.Vencida, (await _db.Suscripciones.SingleAsync()).Estado);

        var intento = await _servicio.RenovarAsync(suscripcionId, "ref-muy-tardia");
        Assert.False(intento.Exito);
    }

    [Fact]
    public async Task Mantenimiento_DescartaSoloLosIntentosPendientesAntiguos()
    {
        await _servicio.SuscribirseAsync("u3", 1);          // quedará abandonado
        _reloj.Advance(TimeSpan.FromHours(25));
        await _servicio.SuscribirseAsync("u4", 1);          // intento reciente

        var resumen = await _mantenimiento.EjecutarAsync();

        Assert.Equal(1, resumen.IntentosDescartados);

        var viejo = await _db.Suscripciones.Include(s => s.Pagos).SingleAsync(s => s.SuscriptorId == "u3");
        Assert.Equal(EstadoSuscripcion.Vencida, viejo.Estado);
        Assert.All(viejo.Pagos, p => Assert.Equal(EstadoPago.Fallido, p.Estado));

        var reciente = await _db.Suscripciones.SingleAsync(s => s.SuscriptorId == "u4");
        Assert.Equal(EstadoSuscripcion.Pendiente, reciente.Estado);
    }

    public void Dispose()
    {
        _db.Dispose();
        _conexion.Dispose();
    }
}