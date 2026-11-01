using ClubResenas.Application.Estadisticas;
using ClubResenas.Domain.Entities;
using ClubResenas.Domain.Enums;
using ClubResenas.Infrastructure.Identity;
using ClubResenas.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClubResenas.Tests;

public class EstadisticasServiceTests : IDisposable
{
    private static readonly DateTime Inicio = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _conexion;
    private readonly AppDbContext _db;
    private readonly EstadisticasService _servicio;

    // u1: asesor aprobado (perfil 1, slug "uno"). u2: asesor suspendido (perfil 2). u3: sin perfil.
    public EstadisticasServiceTests()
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
            new PerfilAsesor { Id = 2, UsuarioId = "u2", NombrePublico = "Dos", Slug = "dos", Estado = EstadoAsesor.Suspendido });
        _db.Categorias.Add(new Categoria { Id = 1, Nombre = "Liga MX", Slug = "liga-mx" });
        _db.SaveChanges();

        _servicio = new EstadisticasService(_db);
    }

    private void Agregar(int perfilId, int dia, ResultadoPrediccion resultado, bool publicada = true)
    {
        _db.Predicciones.Add(new Prediccion
        {
            PerfilAsesorId = perfilId,
            CategoriaId = 1,
            Evento = $"Partido del día {dia}",
            FechaEvento = Inicio.AddDays(dia),
            Mercado = "Resultado final",
            Seleccion = "Gana local",
            Cuota = 2m,
            Unidades = 1m,
            Publicada = publicada,
            Resultado = resultado
        });
        _db.SaveChanges();
    }

    [Fact]
    public async Task PorSlug_SoloCuentaLasPublicadas()
    {
        Agregar(1, 1, ResultadoPrediccion.Ganada);
        Agregar(1, 2, ResultadoPrediccion.Perdida);
        Agregar(1, 3, ResultadoPrediccion.Ganada, publicada: false);   // borrador: no cuenta

        var e = await _servicio.ObtenerPorSlugAsync("uno");

        Assert.NotNull(e);
        Assert.Equal(2, e!.Publicadas);
        Assert.Equal(1, e.Ganadas);
        Assert.Equal(1, e.Perdidas);
    }

    [Fact]
    public async Task PorSlug_AsesorSuspendidoOInexistente_DevuelveNull()
    {
        Agregar(2, 1, ResultadoPrediccion.Ganada);

        Assert.Null(await _servicio.ObtenerPorSlugAsync("dos"));       // suspendido
        Assert.Null(await _servicio.ObtenerPorSlugAsync("no-existe"));
    }

    [Fact]
    public async Task Mias_SoloDelPropioPerfil_YNullSinPerfil()
    {
        Agregar(1, 1, ResultadoPrediccion.Ganada);
        Agregar(2, 1, ResultadoPrediccion.Perdida);   // de otro asesor

        var propias = await _servicio.ObtenerMiasAsync("u1");

        Assert.NotNull(propias);
        Assert.Equal(1, propias!.Publicadas);
        Assert.Equal(1, propias.Ganadas);
        Assert.Null(await _servicio.ObtenerMiasAsync("u3"));   // sin perfil de asesor
    }

    [Fact]
    public async Task ElFiltroDeFechas_IncluyeElInicioYExcluyeElFinal()
    {
        Agregar(1, 1, ResultadoPrediccion.Ganada);
        Agregar(1, 2, ResultadoPrediccion.Ganada);
        Agregar(1, 3, ResultadoPrediccion.Ganada);

        var e = await _servicio.ObtenerPorSlugAsync("uno", desde: Inicio.AddDays(2), hasta: Inicio.AddDays(3));

        Assert.NotNull(e);
        Assert.Equal(1, e!.Publicadas);   // solo la del día 2
    }

    public void Dispose()
    {
        _db.Dispose();
        _conexion.Dispose();
    }
}