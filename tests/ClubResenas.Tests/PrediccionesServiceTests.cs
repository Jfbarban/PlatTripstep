using ClubResenas.Application.Predicciones;
using ClubResenas.Domain.Entities;
using ClubResenas.Domain.Enums;
using ClubResenas.Infrastructure.Identity;
using ClubResenas.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace ClubResenas.Tests;

public class PrediccionesServiceTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly AppDbContext _db;
    private readonly FakeTimeProvider _reloj = new(new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly PrediccionesService _servicio;

    // u1 y u2: asesores aprobados (perfiles 1 y 2). u4: asesor pendiente (perfil 3).
    // u3: usuario sin perfil. Categorías: 1 = Libros, 2 = Música.
    public PrediccionesServiceTests()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        _conexion.Open();

        var opciones = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options;
        _db = new AppDbContext(opciones);
        _db.Database.EnsureCreated();

        _db.Users.AddRange(
            new ApplicationUser { Id = "u1", UserName = "uno" },
            new ApplicationUser { Id = "u2", UserName = "dos" },
            new ApplicationUser { Id = "u3", UserName = "tres" },
            new ApplicationUser { Id = "u4", UserName = "cuatro" });
        _db.PerfilesAsesor.AddRange(
            new PerfilAsesor { Id = 1, UsuarioId = "u1", NombrePublico = "Uno", Slug = "uno", Estado = EstadoAsesor.Aprobado },
            new PerfilAsesor { Id = 2, UsuarioId = "u2", NombrePublico = "Dos", Slug = "dos", Estado = EstadoAsesor.Aprobado },
            new PerfilAsesor { Id = 3, UsuarioId = "u4", NombrePublico = "Cuatro", Slug = "cuatro", Estado = EstadoAsesor.Pendiente });
        _db.Categorias.AddRange(
            new Categoria { Id = 1, Nombre = "Libros", Slug = "libros" },
            new Categoria { Id = 2, Nombre = "Música", Slug = "musica" });
        _db.SaveChanges();

        var acceso = new AccesoPrediccionesService(_db, _reloj);
        _servicio = new PrediccionesService(_db, acceso, _reloj);
    }

    // ---------- auxiliares ----------

    private static DatosPrediccion Datos(string titulo = "Una gran predicción", bool gratuita = false, int? categoriaId = null) =>
        new(titulo,
            "Un resumen suficientemente largo para pasar la validación.",
            new string('x', 60),
            categoriaId, 4, null, gratuita);

    private void AsegurarPlan(int perfilId)
    {
        if (_db.Planes.Any(p => p.PerfilAsesorId == perfilId && p.Activo)) return;

        _db.Planes.Add(new Plan { PerfilAsesorId = perfilId, Nombre = "Mensual", Precio = 50 });
        _db.SaveChanges();
    }

    private async Task<int> CrearYPublicar(string usuario, string titulo, bool gratuita = true, int? categoriaId = null)
    {
        if (!gratuita)
            AsegurarPlan(usuario == "u1" ? 1 : 2);

        var creada = await _servicio.CrearAsync(usuario, Datos(titulo, gratuita, categoriaId));
        Assert.True(creada.Exito, creada.Error);

        var publicada = await _servicio.PublicarAsync(usuario, creada.Valor);
        Assert.True(publicada.Exito, publicada.Error);

        return creada.Valor;
    }

    private async Task SuspenderPerfil(int perfilId)
    {
        (await _db.PerfilesAsesor.SingleAsync(p => p.Id == perfilId)).Estado = EstadoAsesor.Suspendido;
        await _db.SaveChangesAsync();
    }

    // ---------- crear ----------

    [Fact]
    public async Task Crear_AsesorAprobado_GuardaBorrador()
    {
        var r = await _servicio.CrearAsync("u1", Datos());

        Assert.True(r.Exito, r.Error);
        var prediccion = await _db.Predicciones.SingleAsync();
        Assert.False(prediccion.Publicada);
        Assert.Null(prediccion.FechaPublicacion);
        Assert.Equal(1, prediccion.PerfilAsesorId);
    }

    [Theory]
    [InlineData("u3")]   // sin perfil de asesor
    [InlineData("u4")]   // perfil pendiente de aprobación
    public async Task Crear_SinPerfilAprobado_Falla(string usuario)
    {
        var r = await _servicio.CrearAsync(usuario, Datos());

        Assert.False(r.Exito);
        Assert.Empty(await _db.Predicciones.ToListAsync());
    }

    [Theory]
    [InlineData("ab", 4, null, null)]                                  // título muy corto
    [InlineData("Título válido", 6, null, null)]                       // calificación fuera de rango
    [InlineData("Título válido", 4, "javascript:alert(1)", null)]      // URL peligrosa
    [InlineData("Título válido", 4, "ftp://ejemplo.com/foto.png", null)] // esquema no permitido
    [InlineData("Título válido", 4, null, 999)]                        // categoría inexistente
    public async Task Crear_ConDatosInvalidos_Falla(string titulo, int calificacion, string? imagenUrl, int? categoriaId)
    {
        var datos = Datos(titulo) with
        {
            Calificacion = (byte)calificacion,
            ImagenUrl = imagenUrl,
            CategoriaId = categoriaId
        };

        var r = await _servicio.CrearAsync("u1", datos);

        Assert.False(r.Exito);
        Assert.Empty(await _db.Predicciones.ToListAsync());
    }

    // ---------- editar ----------

    [Fact]
    public async Task Editar_PrediccionPropia_CambiaLosDatos()
    {
        var id = (await _servicio.CrearAsync("u1", Datos("Original"))).Valor;

        var r = await _servicio.EditarAsync("u1", id, Datos("Editada", gratuita: true, categoriaId: 1));

        Assert.True(r.Exito, r.Error);
        var prediccion = await _db.Predicciones.SingleAsync();
        Assert.Equal("Editada", prediccion.Titulo);
        Assert.True(prediccion.EsGratuita);
        Assert.Equal(1, prediccion.CategoriaId);
    }

    [Fact]
    public async Task Editar_PrediccionAjena_Falla()
    {
        var id = (await _servicio.CrearAsync("u1", Datos("Original"))).Valor;

        var r = await _servicio.EditarAsync("u2", id, Datos("Robada"));

        Assert.False(r.Exito);
        Assert.Equal("Original", (await _db.Predicciones.SingleAsync()).Titulo);
    }

    // ---------- publicar ----------

    [Fact]
    public async Task Publicar_Gratuita_Funciona_YGuardaLaFecha()
    {
        var ahora = _reloj.GetUtcNow().UtcDateTime;
        var id = (await _servicio.CrearAsync("u1", Datos(gratuita: true))).Valor;

        var r = await _servicio.PublicarAsync("u1", id);

        Assert.True(r.Exito, r.Error);
        var prediccion = await _db.Predicciones.SingleAsync();
        Assert.True(prediccion.Publicada);
        Assert.Equal<DateTime?>(ahora, prediccion.FechaPublicacion);
    }

    [Fact]
    public async Task Publicar_DePagoSinPlanActivo_Falla()
    {
        var id = (await _servicio.CrearAsync("u1", Datos(gratuita: false))).Valor;

        var r = await _servicio.PublicarAsync("u1", id);

        Assert.False(r.Exito);
        Assert.False((await _db.Predicciones.SingleAsync()).Publicada);
    }

    [Fact]
    public async Task Publicar_DePagoConPlanActivo_Funciona()
    {
        AsegurarPlan(1);
        var id = (await _servicio.CrearAsync("u1", Datos(gratuita: false))).Valor;

        var r = await _servicio.PublicarAsync("u1", id);

        Assert.True(r.Exito, r.Error);
        Assert.True((await _db.Predicciones.SingleAsync()).Publicada);
    }

    [Fact]
    public async Task Republicar_ConservaLaFechaOriginal()
    {
        var id = await CrearYPublicar("u1", "Mi predicción");
        var original = (await _db.Predicciones.SingleAsync()).FechaPublicacion;

        _reloj.Advance(TimeSpan.FromDays(5));
        await _servicio.DespublicarAsync("u1", id);
        await _servicio.PublicarAsync("u1", id);

        var prediccion = await _db.Predicciones.SingleAsync();
        Assert.True(prediccion.Publicada);
        Assert.Equal(original, prediccion.FechaPublicacion);
    }

    [Fact]
    public async Task Despublicar_LaRetiraDelListadoPublico()
    {
        var id = await CrearYPublicar("u1", "Mi predicción");
        Assert.Equal(1, (await _servicio.ListarPublicasAsync(new FiltroPredicciones())).Total);

        await _servicio.DespublicarAsync("u1", id);

        Assert.Equal(0, (await _servicio.ListarPublicasAsync(new FiltroPredicciones())).Total);
    }

    // ---------- eliminar ----------

    [Fact]
    public async Task Eliminar_PrediccionPropia_Funciona()
    {
        var id = (await _servicio.CrearAsync("u1", Datos())).Valor;

        var r = await _servicio.EliminarAsync("u1", id);

        Assert.True(r.Exito, r.Error);
        Assert.Empty(await _db.Predicciones.ToListAsync());
    }

    [Fact]
    public async Task Eliminar_PrediccionAjena_Falla()
    {
        var id = (await _servicio.CrearAsync("u1", Datos())).Valor;

        var r = await _servicio.EliminarAsync("u2", id);

        Assert.False(r.Exito);
        Assert.Single(await _db.Predicciones.ToListAsync());
    }

    // ---------- listado público ----------

    [Fact]
    public async Task ListarPublicas_SoloPublicadasDeAsesoresAprobados()
    {
        await CrearYPublicar("u1", "Publicada de uno");
        await _servicio.CrearAsync("u1", Datos("Borrador de uno"));
        await CrearYPublicar("u2", "Publicada de dos");
        await SuspenderPerfil(2);

        var lista = await _servicio.ListarPublicasAsync(new FiltroPredicciones());

        Assert.Equal(1, lista.Total);
        Assert.Equal("Publicada de uno", lista.Items.Single().Titulo);
    }

    [Fact]
    public async Task ListarPublicas_FiltraPorCategoriaAsesorYTexto()
    {
        await CrearYPublicar("u1", "Una predicción de libro", categoriaId: 1);
        await CrearYPublicar("u1", "Una predicción de pizza", categoriaId: 2);
        await CrearYPublicar("u2", "Otra predicción de dos");

        var porCategoria = await _servicio.ListarPublicasAsync(new FiltroPredicciones(SlugCategoria: "libros"));
        Assert.Equal("Una predicción de libro", porCategoria.Items.Single().Titulo);

        var porTexto = await _servicio.ListarPublicasAsync(new FiltroPredicciones(Texto: "pizza"));
        Assert.Equal("Una predicción de pizza", porTexto.Items.Single().Titulo);

        var porAsesor = await _servicio.ListarPublicasAsync(new FiltroPredicciones(SlugAsesor: "dos"));
        Assert.Equal("Otra predicción de dos", porAsesor.Items.Single().Titulo);
    }

    [Fact]
    public async Task ListarPublicas_PaginaYOrdenaDeLaMasNuevaALaMasAntigua()
    {
        for (var i = 1; i <= 5; i++)
        {
            await CrearYPublicar("u1", $"Prediccion {i}");
            _reloj.Advance(TimeSpan.FromMinutes(1));
        }

        var pagina2 = await _servicio.ListarPublicasAsync(new FiltroPredicciones(Pagina: 2, TamanoPagina: 2));

        Assert.Equal(5, pagina2.Total);
        Assert.Equal(3, pagina2.TotalPaginas);
        Assert.Equal(new[] { "Prediccion 3", "Prediccion 2" }, pagina2.Items.Select(r => r.Titulo));
    }

    // ---------- lectura ----------

    [Fact]
    public async Task Leer_GratuitaSinSesion_DevuelveElContenido()
    {
        var id = await CrearYPublicar("u1", "Gratis para todos");

        var lectura = await _servicio.LeerAsync(id, null, false);

        Assert.NotNull(lectura);
        Assert.True(lectura!.PuedeLeer);
        Assert.Equal(new string('x', 60), lectura.Contenido);
    }

    [Fact]
    public async Task Leer_DePagoSinSuscripcion_DevuelveResumenPeroNuncaElContenido()
    {
        var id = await CrearYPublicar("u1", "Solo para suscriptores", gratuita: false);

        var lectura = await _servicio.LeerAsync(id, "u3", false);

        Assert.NotNull(lectura);
        Assert.False(lectura!.PuedeLeer);
        Assert.Null(lectura.Contenido);
        Assert.False(string.IsNullOrEmpty(lectura.Resumen));
        Assert.Equal(MotivoAcceso.RequiereSuscripcion, lectura.Motivo);
    }

    [Fact]
    public async Task Leer_DePagoConSuscripcionActiva_DevuelveElContenido()
    {
        var id = await CrearYPublicar("u1", "Solo para suscriptores", gratuita: false);
        var plan = await _db.Planes.FirstAsync();
        var ahora = _reloj.GetUtcNow().UtcDateTime;

        _db.Suscripciones.Add(new Suscripcion
        {
            SuscriptorId = "u3",
            PlanId = plan.Id,
            PerfilAsesorId = 1,
            Estado = EstadoSuscripcion.Activa,
            FechaInicio = ahora,
            FechaVencimiento = ahora.AddDays(10)
        });
        await _db.SaveChangesAsync();

        var lectura = await _servicio.LeerAsync(id, "u3", false);

        Assert.NotNull(lectura);
        Assert.True(lectura!.PuedeLeer);
        Assert.NotNull(lectura.Contenido);
    }

    [Fact]
    public async Task Leer_Borrador_SoloLoVeSuAutor()
    {
        var id = (await _servicio.CrearAsync("u1", Datos(gratuita: true))).Valor;

        Assert.Null(await _servicio.LeerAsync(id, "u3", false));
        Assert.Null(await _servicio.LeerAsync(id, null, false));

        var delAutor = await _servicio.LeerAsync(id, "u1", false);
        Assert.NotNull(delAutor);
        Assert.True(delAutor!.PuedeLeer);
        Assert.Equal(MotivoAcceso.EsAutor, delAutor.Motivo);
    }

    [Fact]
    public async Task Leer_AsesorSuspendido_SoloLoVeUnAdministrador()
    {
        var id = await CrearYPublicar("u1", "Publicada");
        await SuspenderPerfil(1);

        Assert.Null(await _servicio.LeerAsync(id, "u3", false));
        Assert.Null(await _servicio.LeerAsync(id, "u1", false));   // ni su propio autor suspendido
        Assert.NotNull(await _servicio.LeerAsync(id, "u3", true)); // administrador
    }

    [Fact]
    public async Task Leer_PrediccionInexistente_DevuelveNull()
    {
        Assert.Null(await _servicio.LeerAsync(999, "u3", false));
    }

    // ---------- listados del asesor y categorías ----------

    [Fact]
    public async Task ListarMisPredicciones_SoloLasPropias_IncluyendoBorradores()
    {
        await CrearYPublicar("u1", "Publicada");
        await _servicio.CrearAsync("u1", Datos("Borrador"));
        await CrearYPublicar("u2", "De otro asesor");

        var mias = await _servicio.ListarMisPrediccionesAsync("u1");

        Assert.Equal(2, mias.Count);
        Assert.DoesNotContain(mias, r => r.Titulo == "De otro asesor");
        Assert.Contains(mias, r => !r.Publicada);
    }

    [Fact]
    public async Task ListarCategorias_OrdenadasPorNombre()
    {
        var categorias = await _servicio.ListarCategoriasAsync();

        Assert.Equal(new[] { "Libros", "Música" }, categorias.Select(c => c.Nombre));
    }

    public void Dispose()
    {
        _db.Dispose();
        _conexion.Dispose();
    }
}