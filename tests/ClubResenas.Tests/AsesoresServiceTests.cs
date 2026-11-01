using ClubResenas.Application.Abstractions;
using ClubResenas.Application.Common;
using ClubResenas.Application.Asesores;
using ClubResenas.Domain.Enums;
using ClubResenas.Infrastructure.Identity;
using ClubResenas.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClubResenas.Tests;

public class FakeGestorRoles : IGestorRoles
{
    public List<string> Asignados { get; } = new();
    public List<string> Quitados { get; } = new();

    public Task<bool> AsignarAsesorAsync(string usuarioId)
    {
        Asignados.Add(usuarioId);
        return Task.FromResult(true);
    }

    public Task<bool> QuitarAsesorAsync(string usuarioId)
    {
        Quitados.Add(usuarioId);
        return Task.FromResult(true);
    }
}

public class AsesoresServiceTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly AppDbContext _db;
    private readonly FakeGestorRoles _roles = new();
    private readonly AsesoresService _servicio;

    public AsesoresServiceTests()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        _conexion.Open();

        var opciones = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options;
        _db = new AppDbContext(opciones);
        _db.Database.EnsureCreated();

        _db.Users.AddRange(
            new ApplicationUser { Id = "u1", UserName = "uno" },
            new ApplicationUser { Id = "u2", UserName = "dos" });
        _db.SaveChanges();

        _servicio = new AsesoresService(_db, _roles);
    }

    [Fact]
    public async Task NombreMuyCorto_Falla()
    {
        var r = await _servicio.SolicitarPerfilAsync("u1", "ab", null);
        Assert.False(r.Exito);
    }

    [Fact]
    public async Task SolicitudValida_CreaPerfilPendienteConSlug()
    {
        var r = await _servicio.SolicitarPerfilAsync("u1", "Predicciones de Café", null);

        Assert.True(r.Exito);
        var perfil = await _db.PerfilesAsesor.SingleAsync();
        Assert.Equal(EstadoAsesor.Pendiente, perfil.Estado);
        Assert.Equal("predicciones-de-cafe", perfil.Slug);
    }

    [Fact]
    public async Task SlugRepetido_AgregaSufijo()
    {
        await _servicio.SolicitarPerfilAsync("u1", "Mi Blog", null);
        await _servicio.SolicitarPerfilAsync("u2", "Mi Blog", null);

        var slugs = await _db.PerfilesAsesor.Select(p => p.Slug).OrderBy(s => s).ToListAsync();
        Assert.Equal(new[] { "mi-blog", "mi-blog-2" }, slugs);
    }

    [Fact]
    public async Task UsuarioConPerfil_NoPuedeCrearOtro()
    {
        await _servicio.SolicitarPerfilAsync("u1", "Primero", null);
        var r = await _servicio.SolicitarPerfilAsync("u1", "Segundo", null);

        Assert.False(r.Exito);
        Assert.Equal(1, await _db.PerfilesAsesor.CountAsync());
    }

    [Fact]
    public async Task Aprobar_CambiaEstadoYAsignaRol()
    {
        var creado = await _servicio.SolicitarPerfilAsync("u1", "Mi Blog", null);

        var r = await _servicio.AprobarAsync(creado.Valor);

        Assert.True(r.Exito);
        Assert.Equal(EstadoAsesor.Aprobado, (await _db.PerfilesAsesor.SingleAsync()).Estado);
        Assert.Contains("u1", _roles.Asignados);
    }

    [Fact]
    public async Task Suspender_CambiaEstadoYQuitaRol()
    {
        var creado = await _servicio.SolicitarPerfilAsync("u1", "Mi Blog", null);
        await _servicio.AprobarAsync(creado.Valor);

        var r = await _servicio.SuspenderAsync(creado.Valor);

        Assert.True(r.Exito);
        Assert.Equal(EstadoAsesor.Suspendido, (await _db.PerfilesAsesor.SingleAsync()).Estado);
        Assert.Contains("u1", _roles.Quitados);
    }

    [Fact]
    public async Task AprobarPerfilInexistente_Falla()
    {
        var r = await _servicio.AprobarAsync(999);
        Assert.False(r.Exito);
    }

    [Fact]
    public async Task ObtenerMiPerfil_SinPerfil_DevuelveNull()
    {
        Assert.Null(await _servicio.ObtenerMiPerfilAsync("u1"));
    }

    [Fact]
    public async Task ObtenerMiPerfil_ConPerfil_DevuelveSusDatos()
    {
        await _servicio.SolicitarPerfilAsync("u1", "Mi Blog", "Predicciones de todo");

        var perfil = await _servicio.ObtenerMiPerfilAsync("u1");

        Assert.NotNull(perfil);
        Assert.Equal("Mi Blog", perfil!.NombrePublico);
        Assert.Equal(EstadoAsesor.Pendiente, perfil.Estado);
    }

    [Fact]
    public async Task Listar_FiltraPorEstado()
    {
        var primero = await _servicio.SolicitarPerfilAsync("u1", "Primero", null);
        await _servicio.SolicitarPerfilAsync("u2", "Segundo", null);
        await _servicio.AprobarAsync(primero.Valor);

        var pendientes = await _servicio.ListarAsync(EstadoAsesor.Pendiente);
        var todos = await _servicio.ListarAsync(null);

        Assert.Equal("Segundo", pendientes.Single().NombrePublico);
        Assert.Equal(2, todos.Count);
    }

    public void Dispose()
    {
        _db.Dispose();
        _conexion.Dispose();
    }
}

public class SlugHelperTests
{
    [Theory]
    [InlineData("Predicciones de Café & Más", "predicciones-de-cafe-mas")]
    [InlineData("  Mi   Blog  ", "mi-blog")]
    [InlineData("¡¡¡", "asesor")]
    public void Generar_ProduceSlugLimpio(string entrada, string esperado)
    {
        Assert.Equal(esperado, SlugHelper.Generar(entrada));
    }
}