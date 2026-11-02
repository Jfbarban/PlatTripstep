using System.Security.Claims;
using ClubResenas.Application.Asesores;
using ClubResenas.Application.Estadisticas;
using ClubResenas.Application.Planes;
using ClubResenas.Application.Predicciones;
using ClubResenas.Application.Suscripciones;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClubResenas.Web.Pages.Asesores;

public class PerfilModel : PageModel
{
    private readonly IAsesoresService _asesores;
    private readonly IEstadisticasService _estadisticas;
    private readonly IPlanesService _planes;
    private readonly IPrediccionesService _predicciones;
    private readonly ISuscripcionesService _suscripciones;
    private readonly IConfiguration _config;

    public PerfilModel(
        IAsesoresService asesores, IEstadisticasService estadisticas, IPlanesService planes,
        IPrediccionesService predicciones, ISuscripcionesService suscripciones, IConfiguration config)
    {
        _asesores = asesores;
        _estadisticas = estadisticas;
        _planes = planes;
        _predicciones = predicciones;
        _suscripciones = suscripciones;
        _config = config;
    }

    public AsesorPublicoDto Asesor { get; private set; } = default!;
    public EstadisticasAsesorDto Estadisticas { get; private set; } = default!;
    public List<PlanDto> Planes { get; private set; } = new();
    public List<PrediccionResumenDto> Recientes { get; private set; } = new();
    public SuscripcionDto? MiSuscripcion { get; private set; }

    // Solo se simula si está pedido de forma explícita en la configuración
    public bool PagosSimulados => _config["Pagos:Modo"] == "Simulado";

    private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> OnGetAsync(string slug)
    {
        return await CargarAsync(slug) ? Page() : NotFound();
    }

    public async Task<IActionResult> OnPostSuscribirAsync(string slug, int planId)
    {
        if (User.Identity?.IsAuthenticated != true)
            return Challenge();

        if (!PagosSimulados)
        {
            TempData["Error"] = "Los pagos todavía no están habilitados.";
            return RedirectToPage(new { slug });
        }

        var asesor = await _asesores.ObtenerPublicoPorSlugAsync(slug);
        if (asesor is null)
            return NotFound();

        // El plan debe ser uno de los que este asesor ofrece
        var planes = await _planes.ListarPublicosAsync(asesor.Slug);
        if (planes.All(p => p.Id != planId))
        {
            TempData["Error"] = "Esa membresía no está disponible.";
            return RedirectToPage(new { slug });
        }

        var inicio = await _suscripciones.SuscribirseAsync(UsuarioId, planId);
        if (!inicio.Exito)
        {
            TempData["Error"] = inicio.Error;
            return RedirectToPage(new { slug });
        }

        // Modo de pruebas: el cobro se da por confirmado al instante
        var pago = await _suscripciones.ConfirmarPagoAsync(inicio.Valor, "simulado-" + Guid.NewGuid().ToString("N"));

        if (pago.Exito)
            TempData["Mensaje"] = "¡Listo! Ya tienes acceso a las predicciones de este asesor. " +
                                  "(Modo de pruebas: no se realizó ningún cobro.)";
        else
            TempData["Error"] = pago.Error;

        return RedirectToPage(new { slug });
    }

    private async Task<bool> CargarAsync(string slug)
    {
        var asesor = await _asesores.ObtenerPublicoPorSlugAsync(slug);
        if (asesor is null) return false;

        var estadisticas = await _estadisticas.ObtenerPorSlugAsync(asesor.Slug);
        if (estadisticas is null) return false;

        Asesor = asesor;
        Estadisticas = estadisticas;
        Planes = await _planes.ListarPublicosAsync(asesor.Slug);

        var recientes = await _predicciones.ListarPublicasAsync(
            new FiltroPredicciones(SlugAsesor: asesor.Slug, TamanoPagina: 10));
        Recientes = recientes.Items;

        if (User.Identity?.IsAuthenticated == true)
        {
            var mias = await _suscripciones.ListarMisSuscripcionesAsync(UsuarioId);
            MiSuscripcion = mias.FirstOrDefault(s => s.SlugAsesor == asesor.Slug && s.TieneAcceso);
        }

        return true;
    }
}
