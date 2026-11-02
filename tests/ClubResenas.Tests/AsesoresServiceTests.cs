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

    // ---------- perfil enriquecido ----------

    private static DatosPerfilAsesor Perfil(string nombre = "Mi Blog Pro", string? avatar = null, string? instagram = null) =>
        new(nombre, "Analizo partidos de la Liga MX", avatar, "Fútbol y NBA", instagram, null, null, null);

    [Fact]
    public async Task ActualizarPerfil_ConDatosValidos_GuardaTodoYNoCambiaElSlug()
    {
        await _servicio.SolicitarPerfilAsync("u1", "Mi Blog", null);
        var datos = new DatosPerfilAsesor(
            "Mi Blog Pro", "Analizo partidos", "https://ejemplo.com/foto.jpg", "Fútbol y NBA",
            "https://instagram.com/miblog", "https://t.me/miblog", null, "https://youtube.com/@miblog");

        var r = await _servicio.ActualizarPerfilAsync("u1", datos);

        Assert.True(r.Exito, r.Error);
        Assert.Equal(datos, await _servicio.ObtenerDatosEditablesAsync("u1"));
        Assert.Equal("mi-blog", (await _db.PerfilesAsesor.SingleAsync()).Slug);
    }

    [Fact]
    public async Task ActualizarPerfil_SinPerfil_Falla()
    {
        var r = await _servicio.ActualizarPerfilAsync("u2", Perfil());

        Assert.False(r.Exito);
    }

    [Fact]
    public async Task ActualizarPerfil_ConPerfilSuspendido_Falla()
    {
        var id = (await _servicio.SolicitarPerfilAsync("u1", "Mi Blog", null)).Valor;
        await _servicio.AprobarAsync(id);
        await _servicio.SuspenderAsync(id);

        var r = await _servicio.ActualizarPerfilAsync("u1", Perfil());

        Assert.False(r.Exito);
    }

    [Theory]
    [InlineData("ab", null, null)]                                      // nombre muy corto
    [InlineData("Mi Blog", "javascript:alert(1)", null)]                // esquema peligroso en la foto
    [InlineData("Mi Blog", null, "ftp://ejemplo.com/perfil")]           // esquema no permitido en una red
    [InlineData("Mi Blog", null, "esto no es una url")]                 // no es una URL
    public async Task ActualizarPerfil_ConDatosInvalidos_Falla(string nombre, string? avatar, string? instagram)
    {
        await _servicio.SolicitarPerfilAsync("u1", "Mi Blog", null);

        var r = await _servicio.ActualizarPerfilAsync("u1", Perfil(nombre, avatar, instagram));

        Assert.False(r.Exito);
    }

    [Fact]
    public async Task ObtenerDatosEditables_SinPerfil_DevuelveNull()
    {
        Assert.Null(await _servicio.ObtenerDatosEditablesAsync("u2"));
    }

    // ---------- catálogo ----------

    private async Task<int> CrearAprobado(string usuarioId, string nombre, string? especialidad = null)
    {
        if (!_db.Users.Any(u => u.Id == usuarioId))
        {
            _db.Users.Add(new ApplicationUser { Id = usuarioId, UserName = usuarioId });
            _db.SaveChanges();
        }

        var creado = await _servicio.SolicitarPerfilAsync(usuarioId, nombre, null);
        Assert.True(creado.Exito, creado.Error);

        var actualizado = await _servicio.ActualizarPerfilAsync(
            usuarioId, Perfil(nombre) with { Especialidad = especialidad });
        Assert.True(actualizado.Exito, actualizado.Error);

        var aprobado = await _servicio.AprobarAsync(creado.Valor);
        Assert.True(aprobado.Exito, aprobado.Error);

        return creado.Valor;
    }

    [Fact]
    public async Task ListarCatalogo_SoloAprobados_OrdenadosPorNombre()
    {
        await CrearAprobado("u1", "Zeta");
        await CrearAprobado("u2", "Alfa");
        _db.Users.Add(new ApplicationUser { Id = "u3", UserName = "tres" });
        await _db.SaveChangesAsync();
        await _servicio.SolicitarPerfilAsync("u3", "Beta Pendiente", null);   // sin aprobar

        var catalogo = await _servicio.ListarCatalogoAsync(new FiltroCatalogo());

        Assert.Equal(2, catalogo.Total);
        Assert.Equal(new[] { "Alfa", "Zeta" }, catalogo.Items.Select(a => a.Nombre));
    }

    [Fact]
    public async Task ListarCatalogo_BuscaPorNombreOEspecialidad()
    {
        await CrearAprobado("u1", "Alfa", especialidad: "Tenis");
        await CrearAprobado("u2", "Zeta", especialidad: "NBA");

        var porEspecialidad = await _servicio.ListarCatalogoAsync(new FiltroCatalogo(Texto: "tenis"));
        var porNombre = await _servicio.ListarCatalogoAsync(new FiltroCatalogo(Texto: "zet"));

        Assert.Equal("Alfa", porEspecialidad.Items.Single().Nombre);
        Assert.Equal("Zeta", porNombre.Items.Single().Nombre);
    }

    [Fact]
    public async Task ListarCatalogo_Pagina()
    {
        await CrearAprobado("u1", "Alfa");
        await CrearAprobado("u2", "Beta");
        await CrearAprobado("u3", "Gamma");

        var pagina2 = await _servicio.ListarCatalogoAsync(new FiltroCatalogo(Pagina: 2, TamanoPagina: 2));

        Assert.Equal(3, pagina2.Total);
        Assert.Equal(2, pagina2.TotalPaginas);
        Assert.Equal("Gamma", pagina2.Items.Single().Nombre);
    }

    [Fact]
    public async Task ObtenerPublico_AsesorAprobado_DevuelveSusDatos()
    {
        await CrearAprobado("u1", "Alfa Picks", especialidad: "Tenis");

        var perfil = await _servicio.ObtenerPublicoPorSlugAsync("alfa-picks");

        Assert.NotNull(perfil);
        Assert.Equal("Alfa Picks", perfil!.Nombre);
        Assert.Equal("Tenis", perfil.Especialidad);
    }

    [Fact]
    public async Task ObtenerPublico_SoloSiEstaAprobado_YNoDistingueMayusculas()
    {
        var id = (await _servicio.SolicitarPerfilAsync("u1", "Pendiente Uno", null)).Valor;
        Assert.Null(await _servicio.ObtenerPublicoPorSlugAsync("pendiente-uno"));       // pendiente

        await _servicio.AprobarAsync(id);
        Assert.NotNull(await _servicio.ObtenerPublicoPorSlugAsync("pendiente-uno"));
        Assert.NotNull(await _servicio.ObtenerPublicoPorSlugAsync("PENDIENTE-UNO"));

        await _servicio.SuspenderAsync(id);
        Assert.Null(await _servicio.ObtenerPublicoPorSlugAsync("pendiente-uno"));       // suspendido
        Assert.Null(await _servicio.ObtenerPublicoPorSlugAsync("no-existe"));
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