using System.Security.Claims;
using ClubResenas.Application.Common;
using ClubResenas.Application.Predicciones;
using ClubResenas.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClubResenas.Web.Pages.Asesor;

public class IndexModel : PageModel
{
    private readonly IPrediccionesService _predicciones;
    private readonly TimeProvider _reloj;

    public IndexModel(IPrediccionesService predicciones, TimeProvider reloj)
    {
        _predicciones = predicciones;
        _reloj = reloj;
    }

    public List<PrediccionPropiaDto> Predicciones { get; private set; } = new();
    public DateTime AhoraUtc { get; private set; }

    private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task OnGetAsync()
    {
        AhoraUtc = _reloj.GetUtcNow().UtcDateTime;
        Predicciones = await _predicciones.ListarMisPrediccionesAsync(UsuarioId);
    }

    public Task<IActionResult> OnPostPublicarAsync(int id) =>
        EjecutarAsync(() => _predicciones.PublicarAsync(UsuarioId, id), "Predicción publicada.");

    public Task<IActionResult> OnPostEliminarAsync(int id) =>
        EjecutarAsync(() => _predicciones.EliminarBorradorAsync(UsuarioId, id), "Borrador eliminado.");

    public Task<IActionResult> OnPostAnularAsync(int id) =>
        EjecutarAsync(() => _predicciones.AnularAsync(UsuarioId, id), "Predicción anulada.");

    public Task<IActionResult> OnPostResultadoAsync(int id, ResultadoPrediccion resultado) =>
        EjecutarAsync(() => _predicciones.RegistrarResultadoAsync(UsuarioId, id, resultado), "Resultado registrado.");

    private async Task<IActionResult> EjecutarAsync(Func<Task<Resultado>> accion, string mensajeOk)
    {
        var resultado = await accion();

        if (resultado.Exito)
            TempData["Mensaje"] = mensajeOk;
        else
            TempData["Error"] = resultado.Error;

        return RedirectToPage();
    }
}