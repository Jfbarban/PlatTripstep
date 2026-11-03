using ClubResenas.Application.Predicciones;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClubResenas.Web.Pages;

public class IndexModel : PageModel
{
    private readonly IPrediccionesService _predicciones;
    private readonly TimeProvider _reloj;

    public IndexModel(IPrediccionesService predicciones, TimeProvider reloj)
    {
        _predicciones = predicciones;
        _reloj = reloj;
    }

    public List<PrediccionResumenDto> Proximas { get; private set; } = new();
    public List<PrediccionResumenDto> Gratuitas { get; private set; } = new();

    public async Task OnGetAsync()
    {
        var ahora = _reloj.GetUtcNow().UtcDateTime;

        var proximas = await _predicciones.ListarPublicasAsync(new FiltroPredicciones(
            Desde: ahora, MasProximosPrimero: true, TamanoPagina: 8, SoloPendientes: true));
        Proximas = proximas.Items;

        var gratuitas = await _predicciones.ListarPublicasAsync(new FiltroPredicciones(
            Desde: ahora, MasProximosPrimero: true, TamanoPagina: 5, SoloGratuitas: true, SoloPendientes: true));
        Gratuitas = gratuitas.Items;
    }
}