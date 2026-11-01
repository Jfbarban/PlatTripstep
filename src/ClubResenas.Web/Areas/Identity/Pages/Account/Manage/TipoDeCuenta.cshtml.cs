using System.Security.Claims;
using ClubResenas.Application.Asesores;
using ClubResenas.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClubResenas.Web.Areas.Identity.Pages.Account.Manage;

[Authorize]
public class TipoDeCuentaModel : PageModel
{
    private readonly IAsesoresService _asesores;

    public TipoDeCuentaModel(IAsesoresService asesores)
    {
        _asesores = asesores;
    }

    public PerfilAsesorDto? Perfil { get; private set; }
    public bool EsAdministrador { get; private set; }

    public async Task OnGetAsync()
    {
        var usuarioId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        // El estado de asesor se lee de la base de datos, no de la cookie:
        // así siempre es el valor actual, sin esperar el minuto de actualización del rol
        Perfil = await _asesores.ObtenerMiPerfilAsync(usuarioId);
        EsAdministrador = User.IsInRole(Roles.Administrador);
    }
}