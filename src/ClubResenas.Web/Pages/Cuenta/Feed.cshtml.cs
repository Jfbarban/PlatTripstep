using ClubResenas.Application.Common;
using ClubResenas.Application.Predicciones;
using ClubResenas.Application.Suscripciones;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Security.Claims;

namespace ClubResenas.Web.Pages.Cuenta;

public class FeedModel : PageModel
{
    private readonly IPrediccionesService _predicciones;
    private readonly ISuscripcionesService _suscripciones;

    public FeedModel(IPrediccionesService predicciones, ISuscripcionesService suscripciones)
    {
        _predicciones = predicciones;
        _suscripciones = suscripciones;
    }

    [BindProperty(SupportsGet = true)] public string Tab { get; set; } = "proximas";
    [BindProperty(SupportsGet = true)] public string? AsesorSlug { get; set; }
    [BindProperty(SupportsGet = true)] public string? CompeticionSlug { get; set; }
    [BindProperty(SupportsGet = true)] public int Pagina { get; set; } = 1;

    public ResultadoPaginado<PrediccionFeedDto> Feed { get; private set; } = default!;
    public List<SuscripcionDto> MisAsesores { get; private set; } = new();
    public List<CategoriaDto> Competiciones { get; private set; } = new();

    private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task OnGetAsync()
    {
        var suscripciones = await _suscripciones.ListarMisSuscripcionesAsync(UsuarioId);
        MisAsesores = suscripciones.Where(s => s.TieneAcceso).ToList();

        Competiciones = await _predicciones.ListarCategoriasAsync();

        Feed = await _predicciones.ListarFeedAsync(
            UsuarioId,
            new FiltroFeed(AsesorSlug, CompeticionSlug, Proximas: Tab != "historial", Pagina, 12));
    }
}