using ClubResenas.Application.Asesores;
using ClubResenas.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClubResenas.Web.Pages.Asesores;

public class IndexModel : PageModel
{
    private readonly IAsesoresService _asesores;

    public IndexModel(IAsesoresService asesores)
    {
        _asesores = asesores;
    }

    [BindProperty(SupportsGet = true)]
    public string? Texto { get; set; }

    [BindProperty(SupportsGet = true)]
    public int Pagina { get; set; } = 1;

    public ResultadoPaginado<AsesorCatalogoDto> Resultado { get; private set; } = default!;

    public async Task OnGetAsync()
    {
        Resultado = await _asesores.ListarCatalogoAsync(new FiltroCatalogo(Texto, Pagina, 12));
    }
}