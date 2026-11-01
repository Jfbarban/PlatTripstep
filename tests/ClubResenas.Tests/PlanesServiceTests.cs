using ClubResenas.Application.Planes;
using ClubResenas.Domain.Entities;
using ClubResenas.Domain.Enums;
using ClubResenas.Infrastructure.Identity;
using ClubResenas.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClubResenas.Tests;

public class PlanesServiceTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly AppDbContext _db;
    private readonly PlanesService _servicio;

    // u1 y u2: asesores aprobados. u3: usuario sin perfil.
    public PlanesServiceTests()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        _conexion.Open();

        var opciones = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options;
        _db = new AppDbContext(opciones);
        _db.Database.EnsureCreated();

        _db.Users.AddRange(
            new ApplicationUser { Id = "u1", UserName = "uno" },
            new ApplicationUser { Id = "u2", UserName = "dos" },
            new ApplicationUser { Id = "u3", UserName = "tres" });
        _db.PerfilesAsesor.AddRange(
            new PerfilAsesor { Id = 1, UsuarioId = "u1", NombrePublico = "Uno", Slug = "uno", Estado = EstadoAsesor.Aprobado },
            new PerfilAsesor { Id = 2, UsuarioId = "u2", NombrePublico = "Dos", Slug = "dos", Estado = EstadoAsesor.Aprobado });
        _db.SaveChanges();

        _servicio = new PlanesService(_db);
    }

    private async Task<int> CrearPlanDeU1(string nombre = "Plan básico", decimal precio = 50)
    {
        var r = await _servicio.CrearAsync("u1", nombre, null, precio, PeriodicidadPlan.Mensual);
        Assert.True(r.Exito);
        return r.Valor;
    }

    [Fact]
    public async Task AsesorAprobado_PuedeCrearPlan()
    {
        var r = await _servicio.CrearAsync("u1", "Plan básico", "Acceso total", 50, PeriodicidadPlan.Mensual);

        Assert.True(r.Exito);
        var plan = await _db.Planes.SingleAsync();
        Assert.True(plan.Activo);
        Assert.Equal(1, plan.PerfilAsesorId);
    }

    [Fact]
    public async Task UsuarioSinPerfil_NoPuedeCrearPlan()
    {
        var r = await _servicio.CrearAsync("u3", "Plan básico", null, 50, PeriodicidadPlan.Mensual);
        Assert.False(r.Exito);
    }

    [Fact]
    public async Task PerfilPendiente_NoPuedeCrearPlan()
    {
        _db.PerfilesAsesor.Add(new PerfilAsesor
        {
            UsuarioId = "u3",
            NombrePublico = "Tres",
            Slug = "tres",
            Estado = EstadoAsesor.Pendiente
        });
        _db.SaveChanges();

        var r = await _servicio.CrearAsync("u3", "Plan básico", null, 50, PeriodicidadPlan.Mensual);
        Assert.False(r.Exito);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(9.99)]
    [InlineData(100000.01)]
    public async Task PrecioFueraDeRango_Falla(double precio)
    {
        var r = await _servicio.CrearAsync("u1", "Plan básico", null, (decimal)precio, PeriodicidadPlan.Mensual);
        Assert.False(r.Exito);
    }

    [Fact]
    public async Task Editar_PlanPropio_CambiaDatos()
    {
        var id = await CrearPlanDeU1();

        var r = await _servicio.EditarAsync("u1", id, "Plan premium", "Más cosas", 80);

        Assert.True(r.Exito);
        var plan = await _db.Planes.SingleAsync();
        Assert.Equal("Plan premium", plan.Nombre);
        Assert.Equal(80m, plan.Precio);
    }

    [Fact]
    public async Task Editar_PlanAjeno_Falla()
    {
        var id = await CrearPlanDeU1();

        var r = await _servicio.EditarAsync("u2", id, "Plan robado", null, 99);

        Assert.False(r.Exito);
        Assert.Equal("Plan básico", (await _db.Planes.SingleAsync()).Nombre);
    }

    [Fact]
    public async Task PlanDesactivado_NoApareceEnListadoPublico_PeroSiEnElDelAsesor()
    {
        var id = await CrearPlanDeU1();
        await _servicio.EstablecerActivoAsync("u1", id, false);

        Assert.Empty(await _servicio.ListarPublicosAsync("uno"));
        Assert.Single(await _servicio.ListarMisPlanesAsync("u1"));
    }

    [Fact]
    public async Task ListadoPublico_OrdenaPorPrecio()
    {
        await CrearPlanDeU1("Plan caro", 200);
        await CrearPlanDeU1("Plan barato", 20);

        var lista = await _servicio.ListarPublicosAsync("uno");

        Assert.Equal(new[] { "Plan barato", "Plan caro" }, lista.Select(p => p.Nombre));
    }

    [Fact]
    public async Task Eliminar_PlanSinSuscripciones_Funciona()
    {
        var id = await CrearPlanDeU1();

        var r = await _servicio.EliminarAsync("u1", id);

        Assert.True(r.Exito);
        Assert.Empty(await _db.Planes.ToListAsync());
    }

    [Fact]
    public async Task Eliminar_PlanConSuscripciones_Falla()
    {
        var id = await CrearPlanDeU1();
        _db.Suscripciones.Add(new Suscripcion
        {
            SuscriptorId = "u3",
            PlanId = id,
            PerfilAsesorId = 1,
            Estado = EstadoSuscripcion.Activa,
            FechaInicio = DateTime.UtcNow,
            FechaVencimiento = DateTime.UtcNow.AddDays(30)
        });
        _db.SaveChanges();

        var r = await _servicio.EliminarAsync("u1", id);

        Assert.False(r.Exito);
        Assert.Single(await _db.Planes.ToListAsync());
    }

    public void Dispose()
    {
        _db.Dispose();
        _conexion.Dispose();
    }
}