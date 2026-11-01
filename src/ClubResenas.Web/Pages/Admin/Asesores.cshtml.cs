using ClubResenas.Application.Abstractions;
using ClubResenas.Application.Asesores;
using ClubResenas.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClubResenas.Web.Pages.Admin;

public class AsesoresModel : PageModel
{
    private readonly IAsesoresService _asesores;
    private readonly IDirectorioUsuarios _directorio;

    public AsesoresModel(IAsesoresService asesores, IDirectorioUsuarios directorio)
    {
        _asesores = asesores;
        _directorio = directorio;
    }

    [BindProperty(SupportsGet = true)]
    public EstadoAsesor Estado { get; set; } = EstadoAsesor.Pendiente;

    public List<FilaAsesor> Filas { get; private set; } = new();

    public record FilaAsesor(PerfilAsesorDto Perfil, string Correo);

    public async Task OnGetAsync()
    {
        var perfiles = await _asesores.ListarAsync(Estado);
        var correos = await _directorio.ObtenerCorreosAsync(perfiles.Select(p => p.UsuarioId));

        Filas = perfiles
            .Select(p => new FilaAsesor(p, correos.GetValueOrDefault(p.UsuarioId, "(sin correo)")))
            .ToList();
    }

    public async Task<IActionResult> OnPostAprobarAsync(int id, EstadoAsesor filtro)
    {
        var resultado = await _asesores.AprobarAsync(id);

        if (resultado.Exito)
            TempData["Mensaje"] = "Perfil aprobado. El usuario verá su nuevo rol en menos de un minuto.";
        else
            TempData["Error"] = resultado.Error ?? "Ocurrió un error.";

        return RedirectToPage(new { estado = filtro });
    }

    public async Task<IActionResult> OnPostSuspenderAsync(int id, EstadoAsesor filtro)
    {
        var resultado = await _asesores.SuspenderAsync(id);

        if (resultado.Exito)
            TempData["Mensaje"] = "Perfil suspendido.";
        else
            TempData["Error"] = resultado.Error ?? "Ocurrió un error.";

        return RedirectToPage(new { estado = filtro });
    }
}