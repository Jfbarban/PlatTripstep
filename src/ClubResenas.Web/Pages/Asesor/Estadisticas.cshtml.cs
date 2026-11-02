using System.Security.Claims;
using ClubResenas.Application.Estadisticas;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClubResenas.Web.Pages.Asesor;

public class EstadisticasModel : PageModel
{
    private readonly IEstadisticasService _estadisticas;
    private readonly TimeProvider _reloj;

    public EstadisticasModel(IEstadisticasService estadisticas, TimeProvider reloj)
    {
        _estadisticas = estadisticas;
        _reloj = reloj;
    }

    [BindProperty(SupportsGet = true)]
    public string Periodo { get; set; } = "todo";

    public EstadisticasAsesorDto Estadisticas { get; private set; } = default!;

    private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> OnGetAsync()
    {
        var ahora = _reloj.GetUtcNow().UtcDateTime;

        DateTime? desde = Periodo switch
        {
            "30" => ahora.AddDays(-30),
            "90" => ahora.AddDays(-90),
            _ => null
        };

        var estadisticas = await _estadisticas.ObtenerMiasAsync(UsuarioId, desde);
        if (estadisticas is null)
            return NotFound();

        Estadisticas = estadisticas;
        return Page();
    }
}