using ClubResenas.Application.Predicciones;
using ClubResenas.Domain.Entities;
using ClubResenas.Domain.Enums;
using ClubResenas.Infrastructure.Identity;
using ClubResenas.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace ClubResenas.Tests;

public class AccesoPrediccionesServiceTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly AppDbContext _db;
    private readonly FakeTimeProvider _reloj = new(new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly AccesoPrediccionesService _servicio;

    private const string AutorId = "autor-1";
    private const string SuscriptorId = "sub-1";
    private const string VisitanteId = "otro-1";

    public AccesoPrediccionesServiceTests()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        _conexion.Open();

        var opciones = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options;
        _db = new AppDbContext(opciones);
        _db.Database.EnsureCreated();

        _db.Users.AddRange(
            new ApplicationUser { Id = AutorId, UserName = "autor" },
            new ApplicationUser { Id = SuscriptorId, UserName = "suscriptor" },
            new ApplicationUser { Id = VisitanteId, UserName = "otro" });
        _db.PerfilesAsesor.Add(new PerfilAsesor
        {
            Id = 1,
            UsuarioId = AutorId,
            NombrePublico = "Autor",
            Slug = "autor",
            Estado = EstadoAsesor.Aprobado
        });
        _db.Planes.Add(new Plan { Id = 1, PerfilAsesorId = 1, Nombre = "Mensual", Precio = 50 });
        _db.Categorias.Add(new Categoria { Id = 1, Nombre = "Liga MX", Slug = "liga-mx" });
        _db.SaveChanges();

        _servicio = new AccesoPrediccionesService(_db, _reloj);
    }

    private int CrearPrediccion(bool gratuita, bool publicada = true)
    {
        var r = new Prediccion
        {
            PerfilAsesorId = 1,
            CategoriaId = 1,
            Evento = "Equipo A vs Equipo B",
            FechaEvento = _reloj.GetUtcNow().UtcDateTime.AddDays(1),
            Mercado = "Resultado final",
            Seleccion = "Gana Equipo A",
            Cuota = 1.85m,
            Unidades = 1,
            EsGratuita = gratuita,
            Publicada = publicada
        };
        _db.Predicciones.Add(r);
        _db.SaveChanges();
        return r.Id;
    }

    private void CrearSuscripcion(EstadoSuscripcion estado, DateTime vencimiento)
    {
        _db.Suscripciones.Add(new Suscripcion
        {
            SuscriptorId = SuscriptorId,
            PlanId = 1,
            PerfilAsesorId = 1,
            Estado = estado,
            FechaInicio = vencimiento.AddMonths(-1),
            FechaVencimiento = vencimiento
        });
        _db.SaveChanges();
    }

    [Fact]
    public async Task PrediccionInexistente_NoSeEncuentra()
    {
        var r = await _servicio.VerificarAsync(999, SuscriptorId, false);
        Assert.Equal(MotivoAcceso.PrediccionNoEncontrada, r.Motivo);
    }

    [Fact]
    public async Task PrediccionGratuita_PermiteAVisitanteAnonimo()
    {
        var id = CrearPrediccion(gratuita: true);
        var r = await _servicio.VerificarAsync(id, null, false);
        Assert.True(r.Permitido);
        Assert.Equal(MotivoAcceso.Gratuita, r.Motivo);
    }

    [Fact]
    public async Task PrediccionDePago_SinSesion_RequiereSuscripcion()
    {
        var id = CrearPrediccion(gratuita: false);
        var r = await _servicio.VerificarAsync(id, null, false);
        Assert.False(r.Permitido);
        Assert.Equal(MotivoAcceso.RequiereSuscripcion, r.Motivo);
    }

    [Fact]
    public async Task PrediccionDePago_SinSuscripcion_RequiereSuscripcion()
    {
        var id = CrearPrediccion(gratuita: false);
        var r = await _servicio.VerificarAsync(id, VisitanteId, false);
        Assert.False(r.Permitido);
    }

    [Fact]
    public async Task PrediccionDePago_ConSuscripcionActiva_Permite()
    {
        var id = CrearPrediccion(gratuita: false);
        CrearSuscripcion(EstadoSuscripcion.Activa, _reloj.GetUtcNow().UtcDateTime.AddDays(10));

        var r = await _servicio.VerificarAsync(id, SuscriptorId, false);

        Assert.True(r.Permitido);
        Assert.Equal(MotivoAcceso.SuscripcionActiva, r.Motivo);
    }

    [Fact]
    public async Task SuscripcionVencida_NoPermite()
    {
        var id = CrearPrediccion(gratuita: false);
        CrearSuscripcion(EstadoSuscripcion.Activa, _reloj.GetUtcNow().UtcDateTime.AddDays(10));

        _reloj.Advance(TimeSpan.FromDays(11));   // pasa la fecha de vencimiento

        var r = await _servicio.VerificarAsync(id, SuscriptorId, false);
        Assert.False(r.Permitido);
    }

    [Fact]
    public async Task SuscripcionCancelada_ConTiempoRestante_SiPermite()
    {
        var id = CrearPrediccion(gratuita: false);
        CrearSuscripcion(EstadoSuscripcion.Cancelada, _reloj.GetUtcNow().UtcDateTime.AddDays(10));

        var r = await _servicio.VerificarAsync(id, SuscriptorId, false);

        Assert.True(r.Permitido);
    }

    [Fact]
    public async Task SuscripcionCancelada_YaVencida_NoPermite()
    {
        var id = CrearPrediccion(gratuita: false);
        CrearSuscripcion(EstadoSuscripcion.Cancelada, _reloj.GetUtcNow().UtcDateTime.AddDays(10));

        _reloj.Advance(TimeSpan.FromDays(11));

        var r = await _servicio.VerificarAsync(id, SuscriptorId, false);
        Assert.False(r.Permitido);
    }

    [Fact]
    public async Task SuscripcionPendiente_NoPermite()
    {
        var id = CrearPrediccion(gratuita: false);
        CrearSuscripcion(EstadoSuscripcion.Pendiente, _reloj.GetUtcNow().UtcDateTime.AddDays(10));

        var r = await _servicio.VerificarAsync(id, SuscriptorId, false);
        Assert.False(r.Permitido);
    }

    [Fact]
    public async Task Borrador_SoloLoVenAutorYAdministrador()
    {
        var id = CrearPrediccion(gratuita: true, publicada: false);

        Assert.Equal(MotivoAcceso.PrediccionNoEncontrada,
            (await _servicio.VerificarAsync(id, VisitanteId, false)).Motivo);
        Assert.Equal(MotivoAcceso.EsAutor,
            (await _servicio.VerificarAsync(id, AutorId, false)).Motivo);
        Assert.Equal(MotivoAcceso.EsAdministrador,
            (await _servicio.VerificarAsync(id, VisitanteId, true)).Motivo);
    }

    public void Dispose()
    {
        _db.Dispose();
        _conexion.Dispose();
    }
}