using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ClubResenas.Application.Asesores;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClubResenas.Web.Pages.Cuenta;

public class SerAsesorModel : PageModel
{
    private readonly IAsesoresService _asesores;

    public SerAsesorModel(IAsesoresService asesores)
    {
        _asesores = asesores;
    }

    public PerfilAsesorDto? Perfil { get; private set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required(ErrorMessage = "El nombre público es obligatorio.")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Debe tener entre 3 y 100 caracteres.")]
        [Display(Name = "Nombre público")]
        public string NombrePublico { get; set; } = "";

        [StringLength(1000, ErrorMessage = "Máximo 1000 caracteres.")]
        [Display(Name = "Biografía")]
        public string? Biografia { get; set; }
    }

    private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task OnGetAsync()
    {
        Perfil = await _asesores.ObtenerMiPerfilAsync(UsuarioId);
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Perfil = await _asesores.ObtenerMiPerfilAsync(UsuarioId);
        if (Perfil is not null)
            return RedirectToPage();      // ya tiene perfil: nada que enviar

        if (!ModelState.IsValid)
            return Page();

        var resultado = await _asesores.SolicitarPerfilAsync(
            UsuarioId, Input.NombrePublico, Input.Biografia);

        if (!resultado.Exito)
        {
            ModelState.AddModelError(string.Empty, resultado.Error!);
            return Page();
        }

        TempData["Mensaje"] = "Recibimos tu solicitud. Un administrador la revisará pronto.";
        return RedirectToPage();
    }
}