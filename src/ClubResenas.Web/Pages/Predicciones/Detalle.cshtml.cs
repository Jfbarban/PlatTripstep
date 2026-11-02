using System.Security.Claims;
using ClubResenas.Application.Predicciones;
using ClubResenas.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClubResenas.Web.Pages.Predicciones;

public class DetalleModel : PageModel
{
    private readonly IPrediccionesService _predicciones;

    public DetalleModel(IPrediccionesService predicciones)
    {
        _predicciones = predicciones;
    }

    public LecturaPrediccionDto Prediccion { get; private set; } = default!;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        // Para un visitante sin sesión, el identificador es null
        var usuarioId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        var lectura = await _predicciones.LeerAsync(id, usuarioId, User.IsInRole(Roles.Administrador));
        if (lectura is null)
            return NotFound();

        Prediccion = lectura;
        return Page();
    }
}