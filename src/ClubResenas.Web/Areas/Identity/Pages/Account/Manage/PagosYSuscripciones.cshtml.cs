using System.Security.Claims;
using ClubResenas.Application.Asesores;
using ClubResenas.Application.Predicciones;
using ClubResenas.Application.Suscripciones;
using ClubResenas.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClubResenas.Web.Areas.Identity.Pages.Account.Manage;

[Authorize]
public class PagosYSuscripcionesModel : PageModel
{
    private readonly ISuscripcionesService _suscripciones;
    private readonly IAsesoresService _asesores;
    private readonly IPrediccionesService _predicciones;

    public PagosYSuscripcionesModel(
        ISuscripcionesService suscripciones,
        IAsesoresService asesores,
        IPrediccionesService predicciones)
    {
        _suscripciones = suscripciones;
        _asesores = asesores;
        _predicciones = predicciones;
    }

    public List<SuscripcionDto> Suscripciones { get; private set; } = new();
    public PerfilAsesorDto? Perfil { get; private set; }
    public List<PrediccionPropiaDto> Publicadas { get; private set; } = new();

    public bool EsAsesorActivo => Perfil?.Estado == EstadoAsesor.Aprobado;

    public async Task OnGetAsync()
    {
        var usuarioId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        Suscripciones = await _suscripciones.ListarMisSuscripcionesAsync(usuarioId);
        Perfil = await _asesores.ObtenerMiPerfilAsync(usuarioId);

        if (EsAsesorActivo)
        {
            var mias = await _predicciones.ListarMisPrediccionesAsync(usuarioId);
            Publicadas = mias.Where(r => r.Publicada).ToList();
        }
    }
}