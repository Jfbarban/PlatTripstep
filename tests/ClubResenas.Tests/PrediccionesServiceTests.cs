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

    // u1 y u2: asesores aprobados (perfiles 1 y 2). u4: asesor pendiente (perfil 3). u3: sin perfil.
    // Competiciones: 1 = Fútbol - Liga MX, 2 = NBA.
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
            new Categoria { Id = 1, Nombre = "Fútbol - Liga MX", Slug = "futbol-liga-mx" },
            new Categoria { Id = 2, Nombre = "NBA", Slug = "nba" });
        _db.SaveChanges();

        var acceso = new AccesoPrediccionesService(_db, _reloj);
        _servicio = new PrediccionesService(_db, acceso, _reloj);
    }

    // ---------- auxiliares ----------

    private DateTime EnDias(double dias) => _reloj.GetUtcNow().UtcDateTime.AddDays(dias);

    private DatosPrediccion Datos(string evento = "América vs Chivas", bool gratuita = false,
        int categoriaId = 1, double diasAlEvento = 1) =>
        new(evento, categoriaId, EnDias(diasAlEvento), "Resultado final",
            "Gana América", 1.85m, 1.5m, "Análisis de prueba", gratuita);

    private void AsegurarPlan(int perfilId)
    {
        if (_db.Planes.Any(p => p.PerfilAsesorId == perfilId && p.Activo)) return;

        _db.Planes.Add(new Plan { PerfilAsesorId = perfilId, Nombre = "Mensual", Precio = 50 });
        _db.SaveChanges();
    }

    private async Task<int> CrearYPublicar(string usuario, string evento = "América vs Chivas",
        bool gratuita = true, int categoriaId = 1, double diasAlEvento = 1)
    {
        if (!gratuita)
            AsegurarPlan(usuario == "u1" ? 1 : 2);

        var creada = await _servicio.CrearAsync(usuario, Datos(evento, gratuita, categoriaId, diasAlEvento));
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
    public async Task Crear_AsesorAprobado_GuardaBorradorPendiente()
    {
        var r = await _servicio.CrearAsync("u1", Datos());

        Assert.True(r.Exito, r.Error);
        var p = await _db.Predicciones.SingleAsync();
        Assert.False(p.Publicada);
        Assert.Equal(ResultadoPrediccion.Pendiente, p.Resultado);
        Assert.Null(p.FechaPublicacion);
        Assert.Equal(1, p.PerfilAsesorId);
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
    [InlineData("ab", "Gana América", 1.85, 1.5, 1, 1)]                 // evento muy corto
    [InlineData("América vs Chivas", "A", 1.85, 1.5, 1, 1)]             // selección muy corta
    [InlineData("América vs Chivas", "Gana América", 1.0, 1.5, 1, 1)]   // cuota menor a 1.01
    [InlineData("América vs Chivas", "Gana América", 1.85, 0, 1, 1)]    // cero unidades
    [InlineData("América vs Chivas", "Gana América", 1.85, 11, 1, 1)]   // demasiadas unidades
    [InlineData("América vs Chivas", "Gana América", 1.85, 1.5, 999, 1)] // competición inexistente
    [InlineData("América vs Chivas", "Gana América", 1.85, 1.5, 1, -1)]  // evento en el pasado
    [InlineData("América vs Chivas", "Gana América", 1.85, 1.5, 1, 400)] // evento a más de un año
    public async Task Crear_ConDatosInvalidos_Falla(
        string evento, string seleccion, double cuota, double unidades, int categoriaId, double dias)
    {
        var datos = Datos(evento, categoriaId: categoriaId, diasAlEvento: dias) with
        {
            Seleccion = seleccion,
            Cuota = (decimal)cuota,
            Unidades = (decimal)unidades
        };

        var r = await _servicio.CrearAsync("u1", datos);

        Assert.False(r.Exito);
        Assert.Empty(await _db.Predicciones.ToListAsync());
    }

    // ---------- editar borrador ----------

    [Fact]
    public async Task EditarBorrador_Propio_CambiaLosDatos()
    {
        var id = (await _servicio.CrearAsync("u1", Datos())).Valor;

        var r = await _servicio.EditarBorradorAsync("u1", id,
            Datos("Pumas vs Cruz Azul", gratuita: true, categoriaId: 2));

        Assert.True(r.Exito, r.Error);
        var p = await _db.Predicciones.SingleAsync();
        Assert.Equal("Pumas vs Cruz Azul", p.Evento);
        Assert.True(p.EsGratuita);
        Assert.Equal(2, p.CategoriaId);
    }

    [Fact]
    public async Task EditarBorrador_Ajeno_Falla()
    {
        var id = (await _servicio.CrearAsync("u1", Datos())).Valor;

        var r = await _servicio.EditarBorradorAsync("u2", id, Datos("Robado"));

        Assert.False(r.Exito);
        Assert.Equal("América vs Chivas", (await _db.Predicciones.SingleAsync()).Evento);
    }

    [Fact]
    public async Task EditarBorrador_YaPublicada_Falla()
    {
        var id = await CrearYPublicar("u1");

        var r = await _servicio.EditarBorradorAsync("u1", id, Datos("Cambiado"));

        Assert.False(r.Exito);
        Assert.Equal("América vs Chivas", (await _db.Predicciones.SingleAsync()).Evento);
    }

    // ---------- publicar ----------

    [Fact]
    public async Task Publicar_Gratuita_FuncionaYGuardaLaFecha()
    {
        var ahora = _reloj.GetUtcNow().UtcDateTime;
        var id = (await _servicio.CrearAsync("u1", Datos(gratuita: true))).Valor;

        var r = await _servicio.PublicarAsync("u1", id);

        Assert.True(r.Exito, r.Error);
        var p = await _db.Predicciones.SingleAsync();
        Assert.True(p.Publicada);
        Assert.Equal<DateTime?>(ahora, p.FechaPublicacion);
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
    public async Task Publicar_ConElEventoYaComenzado_Falla()
    {
        var id = (await _servicio.CrearAsync("u1", Datos(gratuita: true))).Valor;   // evento en 1 día

        _reloj.Advance(TimeSpan.FromDays(2));
        var r = await _servicio.PublicarAsync("u1", id);

        Assert.False(r.Exito);
        Assert.False((await _db.Predicciones.SingleAsync()).Publicada);
    }

    // ---------- eliminar borrador ----------

    [Fact]
    public async Task EliminarBorrador_Funciona()
    {
        var id = (await _servicio.CrearAsync("u1", Datos())).Valor;

        var r = await _servicio.EliminarBorradorAsync("u1", id);

        Assert.True(r.Exito, r.Error);
        Assert.Empty(await _db.Predicciones.ToListAsync());
    }

    [Fact]
    public async Task EliminarBorrador_YaPublicada_Falla()
    {
        var id = await CrearYPublicar("u1");

        var r = await _servicio.EliminarBorradorAsync("u1", id);

        Assert.False(r.Exito);
        Assert.Single(await _db.Predicciones.ToListAsync());
    }

    // ---------- resultado ----------

    [Fact]
    public async Task RegistrarResultado_DespuesDelEvento_Funciona()
    {
        var id = await CrearYPublicar("u1");

        _reloj.Advance(TimeSpan.FromDays(2));
        var r = await _servicio.RegistrarResultadoAsync("u1", id, ResultadoPrediccion.Ganada);

        Assert.True(r.Exito, r.Error);
        var p = await _db.Predicciones.SingleAsync();
        Assert.Equal(ResultadoPrediccion.Ganada, p.Resultado);
        Assert.NotNull(p.FechaResultado);
    }

    [Fact]
    public async Task RegistrarResultado_AntesDelEvento_Falla()
    {
        var id = await CrearYPublicar("u1");

        var r = await _servicio.RegistrarResultadoAsync("u1", id, ResultadoPrediccion.Ganada);

        Assert.False(r.Exito);
        Assert.Equal(ResultadoPrediccion.Pendiente, (await _db.Predicciones.SingleAsync()).Resultado);
    }

    [Fact]
    public async Task RegistrarResultado_SoloSePuedeUnaVez()
    {
        var id = await CrearYPublicar("u1");
        _reloj.Advance(TimeSpan.FromDays(2));
        await _servicio.RegistrarResultadoAsync("u1", id, ResultadoPrediccion.Ganada);

        var segundo = await _servicio.RegistrarResultadoAsync("u1", id, ResultadoPrediccion.Perdida);

        Assert.False(segundo.Exito);
        Assert.Equal(ResultadoPrediccion.Ganada, (await _db.Predicciones.SingleAsync()).Resultado);
    }

    [Theory]
    [InlineData(ResultadoPrediccion.Pendiente)]
    [InlineData(ResultadoPrediccion.Anulada)]
    public async Task RegistrarResultado_ConValoresNoPermitidos_Falla(ResultadoPrediccion resultado)
    {
        var id = await CrearYPublicar("u1");
        _reloj.Advance(TimeSpan.FromDays(2));

        var r = await _servicio.RegistrarResultadoAsync("u1", id, resultado);

        Assert.False(r.Exito);
    }

    [Fact]
    public async Task RegistrarResultado_DePrediccionAjena_Falla()
    {
        var id = await CrearYPublicar("u1");
        _reloj.Advance(TimeSpan.FromDays(2));

        var r = await _servicio.RegistrarResultadoAsync("u2", id, ResultadoPrediccion.Ganada);

        Assert.False(r.Exito);
        Assert.Equal(ResultadoPrediccion.Pendiente, (await _db.Predicciones.SingleAsync()).Resultado);
    }

    // ---------- anular ----------

    [Fact]
    public async Task Anular_AntesDelEvento_Funciona()
    {
        var id = await CrearYPublicar("u1");

        var r = await _servicio.AnularAsync("u1", id);

        Assert.True(r.Exito, r.Error);
        Assert.Equal(ResultadoPrediccion.Anulada, (await _db.Predicciones.SingleAsync()).Resultado);
    }

    [Fact]
    public async Task Anular_DespuesDeIniciado_Falla()
    {
        var id = await CrearYPublicar("u1");

        _reloj.Advance(TimeSpan.FromDays(2));
        var r = await _servicio.AnularAsync("u1", id);

        Assert.False(r.Exito);
        Assert.Equal(ResultadoPrediccion.Pendiente, (await _db.Predicciones.SingleAsync()).Resultado);
    }

    [Fact]
    public async Task Anular_UnaPrediccionConResultado_Falla()
    {
        var id = await CrearYPublicar("u1");
        _reloj.Advance(TimeSpan.FromDays(2));
        await _servicio.RegistrarResultadoAsync("u1", id, ResultadoPrediccion.Ganada);

        var r = await _servicio.AnularAsync("u1", id);

        Assert.False(r.Exito);
        Assert.Equal(ResultadoPrediccion.Ganada, (await _db.Predicciones.SingleAsync()).Resultado);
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
        Assert.Equal("Publicada de uno", lista.Items.Single().Evento);
    }

    [Fact]
    public async Task ListarPublicas_FiltraPorCompeticionAsesorYTexto()
    {
        await CrearYPublicar("u1", "América vs Chivas", categoriaId: 1);
        await CrearYPublicar("u1", "Lakers vs Celtics", categoriaId: 2);
        await CrearYPublicar("u2", "Pumas vs Toluca", categoriaId: 1);

        var porCompeticion = await _servicio.ListarPublicasAsync(new FiltroPredicciones(SlugCategoria: "nba"));
        Assert.Equal("Lakers vs Celtics", porCompeticion.Items.Single().Evento);

        var porTexto = await _servicio.ListarPublicasAsync(new FiltroPredicciones(Texto: "pumas"));
        Assert.Equal("Pumas vs Toluca", porTexto.Items.Single().Evento);

        var porAsesor = await _servicio.ListarPublicasAsync(new FiltroPredicciones(SlugAsesor: "dos"));
        Assert.Equal("Pumas vs Toluca", porAsesor.Items.Single().Evento);
    }

    [Fact]
    public async Task ListarPublicas_LaBusquedaNoMiraLaSeleccion()
    {
        await CrearYPublicar("u1", "América vs Chivas");   // la selección es "Gana América"

        var porSeleccion = await _servicio.ListarPublicasAsync(new FiltroPredicciones(Texto: "Gana"));
        var porEvento = await _servicio.ListarPublicasAsync(new FiltroPredicciones(Texto: "Chivas"));

        Assert.Equal(0, porSeleccion.Total);
        Assert.Equal(1, porEvento.Total);
    }

    [Fact]
    public async Task ListarPublicas_PaginaYOrdenaPorFechaDeEventoDescendente()
    {
        for (var i = 1; i <= 5; i++)
            await CrearYPublicar("u1", $"Partido {i}", diasAlEvento: i);

        var pagina2 = await _servicio.ListarPublicasAsync(new FiltroPredicciones(Pagina: 2, TamanoPagina: 2));

        Assert.Equal(5, pagina2.Total);
        Assert.Equal(3, pagina2.TotalPaginas);
        Assert.Equal(new[] { "Partido 3", "Partido 2" }, pagina2.Items.Select(p => p.Evento));
    }

    [Fact]
    public async Task ListarPublicas_RangoDeFechasYProximosPrimero()
    {
        for (var i = 1; i <= 3; i++)
            await CrearYPublicar("u1", $"Partido {i}", diasAlEvento: i);

        var filtro = new FiltroPredicciones(Desde: EnDias(1.5), Hasta: EnDias(3.5), MasProximosPrimero: true);
        var lista = await _servicio.ListarPublicasAsync(filtro);

        Assert.Equal(new[] { "Partido 2", "Partido 3" }, lista.Items.Select(p => p.Evento));
    }

    // ---------- lectura ----------

    [Fact]
    public async Task Leer_Gratuita_SinSesion_DevuelveTodo()
    {
        var id = await CrearYPublicar("u1", gratuita: true);

        var lectura = await _servicio.LeerAsync(id, null, false);

        Assert.NotNull(lectura);
        Assert.True(lectura!.PuedeLeer);
        Assert.Equal("Gana América", lectura.Seleccion);
        Assert.Equal(1.85m, lectura.Cuota);
        Assert.Equal(1.5m, lectura.Unidades);
    }

    [Fact]
    public async Task Leer_DePagoSinSuscripcion_NuncaDevuelveLoProtegido()
    {
        var id = await CrearYPublicar("u1", gratuita: false);

        var lectura = await _servicio.LeerAsync(id, "u3", false);

        Assert.NotNull(lectura);
        Assert.False(lectura!.PuedeLeer);
        Assert.Equal("América vs Chivas", lectura.Evento);   // lo público sí se ve
        Assert.Null(lectura.Seleccion);
        Assert.Null(lectura.Cuota);
        Assert.Null(lectura.Unidades);
        Assert.Null(lectura.Analisis);
        Assert.Equal(MotivoAcceso.RequiereSuscripcion, lectura.Motivo);
    }

    [Fact]
    public async Task Leer_DePagoConSuscripcionActiva_DevuelveTodo()
    {
        var id = await CrearYPublicar("u1", gratuita: false);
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
        Assert.Equal("Gana América", lectura.Seleccion);
    }

    [Fact]
    public async Task Leer_Borrador_SoloLoVeSuAutor()
    {
        var id = (await _servicio.CrearAsync("u1", Datos(gratuita: true))).Valor;

        Assert.Null(await _servicio.LeerAsync(id, "u3", false));
        Assert.Null(await _servicio.LeerAsync(id, null, false));

        var delAutor = await _servicio.LeerAsync(id, "u1", false);
        Assert.NotNull(delAutor);
        Assert.Equal(MotivoAcceso.EsAutor, delAutor!.Motivo);
    }

    [Fact]
    public async Task Leer_AsesorSuspendido_SoloLoVeUnAdministrador()
    {
        var id = await CrearYPublicar("u1");
        await SuspenderPerfil(1);

        Assert.Null(await _servicio.LeerAsync(id, "u3", false));
        Assert.Null(await _servicio.LeerAsync(id, "u1", false));
        Assert.NotNull(await _servicio.LeerAsync(id, "u3", true));
    }

    [Fact]
    public async Task Leer_PrediccionInexistente_DevuelveNull()
    {
        Assert.Null(await _servicio.LeerAsync(999, "u3", false));
    }

    // ---------- panel del asesor ----------

    [Fact]
    public async Task ListarMisPredicciones_SoloLasPropias_IncluyendoBorradores()
    {
        await CrearYPublicar("u1", "Publicada");
        await _servicio.CrearAsync("u1", Datos("Borrador"));
        await CrearYPublicar("u2", "De otro asesor");

        var mias = await _servicio.ListarMisPrediccionesAsync("u1");

        Assert.Equal(2, mias.Count);
        Assert.DoesNotContain(mias, p => p.Evento == "De otro asesor");
        Assert.Contains(mias, p => !p.Publicada);
    }

    // ---------- feed y filtros nuevos ----------

    private void Suscribir(string suscriptorId, int perfilId,
        EstadoSuscripcion estado = EstadoSuscripcion.Activa, double diasParaVencer = 30)
    {
        AsegurarPlan(perfilId);
        var plan = _db.Planes.First(p => p.PerfilAsesorId == perfilId);
        var ahora = _reloj.GetUtcNow().UtcDateTime;

        _db.Suscripciones.Add(new Suscripcion
        {
            SuscriptorId = suscriptorId,
            PlanId = plan.Id,
            PerfilAsesorId = perfilId,
            Estado = estado,
            FechaInicio = ahora,
            FechaVencimiento = ahora.AddDays(diasParaVencer)
        });
        _db.SaveChanges();
    }

    [Fact]
    public async Task ListarPublicas_FiltraSoloGratuitasYSoloPendientes()
    {
        await CrearYPublicar("u1", "Gratuita pendiente", gratuita: true);
        await CrearYPublicar("u1", "De pago pendiente", gratuita: false);
        var anulada = await CrearYPublicar("u1", "Gratuita anulada", gratuita: true);
        await _servicio.AnularAsync("u1", anulada);

        var gratuitas = await _servicio.ListarPublicasAsync(new FiltroPredicciones(SoloGratuitas: true));
        var pendientes = await _servicio.ListarPublicasAsync(new FiltroPredicciones(SoloPendientes: true));

        Assert.Equal(2, gratuitas.Total);    // la pendiente y la anulada
        Assert.Equal(2, pendientes.Total);   // las dos que no fueron anuladas
    }

    [Fact]
    public async Task Feed_SoloMuestraLosAsesoresConMembresiaVigente_ConElContenidoCompleto()
    {
        await CrearYPublicar("u1", "De mi asesor", gratuita: false);
        await CrearYPublicar("u2", "De otro asesor", gratuita: false);
        Suscribir("u3", perfilId: 1);

        var feed = await _servicio.ListarFeedAsync("u3", new FiltroFeed());

        var item = feed.Items.Single();
        Assert.Equal("De mi asesor", item.Evento);
        Assert.Equal("Gana América", item.Seleccion);
    }

    [Fact]
    public async Task Feed_ConMembresiaVencidaOPendiente_NoMuestraNada()
    {
        await CrearYPublicar("u1", "Del asesor", gratuita: false);
        Suscribir("u3", perfilId: 1, diasParaVencer: -1);                        // venció ayer
        Suscribir("u4", perfilId: 1, estado: EstadoSuscripcion.Pendiente);       // sin pagar

        Assert.Equal(0, (await _servicio.ListarFeedAsync("u3", new FiltroFeed())).Total);
        Assert.Equal(0, (await _servicio.ListarFeedAsync("u4", new FiltroFeed())).Total);
    }

    [Fact]
    public async Task Feed_ConMembresiaCanceladaPeroConTiempo_SiMuestra()
    {
        await CrearYPublicar("u1", "Del asesor", gratuita: false);
        Suscribir("u3", perfilId: 1, estado: EstadoSuscripcion.Cancelada, diasParaVencer: 10);

        var feed = await _servicio.ListarFeedAsync("u3", new FiltroFeed());

        Assert.Equal(1, feed.Total);
    }

    [Fact]
    public async Task Feed_SeparaProximasDeHistorial()
    {
        await CrearYPublicar("u1", "Ya jugado", diasAlEvento: 1);
        await CrearYPublicar("u1", "Por jugar", diasAlEvento: 3);
        Suscribir("u3", perfilId: 1);

        _reloj.Advance(TimeSpan.FromDays(2));   // el primero ya empezó, el segundo no

        var proximas = await _servicio.ListarFeedAsync("u3", new FiltroFeed(Proximas: true));
        var historial = await _servicio.ListarFeedAsync("u3", new FiltroFeed(Proximas: false));

        Assert.Equal("Por jugar", proximas.Items.Single().Evento);
        Assert.Equal("Ya jugado", historial.Items.Single().Evento);
    }

    [Fact]
    public async Task Feed_FiltraPorCompeticionYPorAsesor()
    {
        await CrearYPublicar("u1", "Liga MX de uno", categoriaId: 1);
        await CrearYPublicar("u1", "NBA de uno", categoriaId: 2);
        await CrearYPublicar("u2", "Liga MX de dos", categoriaId: 1);
        Suscribir("u3", perfilId: 1);
        Suscribir("u3", perfilId: 2);

        var porCompeticion = await _servicio.ListarFeedAsync("u3", new FiltroFeed(SlugCategoria: "nba"));
        var porAsesor = await _servicio.ListarFeedAsync("u3", new FiltroFeed(SlugAsesor: "dos"));

        Assert.Equal("NBA de uno", porCompeticion.Items.Single().Evento);
        Assert.Equal("Liga MX de dos", porAsesor.Items.Single().Evento);
    }

    [Fact]
    public async Task Feed_NoMuestraLasPrediccionesDeUnAsesorSuspendido()
    {
        await CrearYPublicar("u1", "Del asesor");
        Suscribir("u3", perfilId: 1);
        await SuspenderPerfil(1);

        var feed = await _servicio.ListarFeedAsync("u3", new FiltroFeed());

        Assert.Equal(0, feed.Total);
    }

    public void Dispose()
    {
        _db.Dispose();
        _conexion.Dispose();
    }
}