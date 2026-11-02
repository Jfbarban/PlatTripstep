using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ClubResenas.Application.Asesores;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClubResenas.Web.Pages.Asesor;

public class PerfilModel : PageModel
{
    private readonly IAsesoresService _asesores;

    public PerfilModel(IAsesoresService asesores)
    {
        _asesores = asesores;
    }

    public PerfilAsesorDto? Perfil { get; private set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public class InputModel
    {
        [Required(ErrorMessage = "El nombre público es obligatorio.")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Debe tener entre 3 y 100 caracteres.")]
        [Display(Name = "Nombre público")]
        public string NombrePublico { get; set; } = "";

        [StringLength(1000, ErrorMessage = "Máximo 1000 caracteres.")]
        [Display(Name = "Presentación")]
        public string? Biografia { get; set; }

        [StringLength(100, ErrorMessage = "Máximo 100 caracteres.")]
        [Display(Name = "Especialidad")]
        public string? Especialidad { get; set; }

        [StringLength(500)]
        [Display(Name = "Foto (enlace a una imagen)")]
        public string? AvatarUrl { get; set; }

        [StringLength(300)]
        [Display(Name = "Instagram")]
        public string? InstagramUrl { get; set; }

        [StringLength(300)]
        [Display(Name = "Telegram")]
        public string? TelegramUrl { get; set; }

        [StringLength(300)]
        [Display(Name = "X")]
        public string? XUrl { get; set; }

        [StringLength(300)]
        [Display(Name = "YouTube")]
        public string? YouTubeUrl { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        Perfil = await _asesores.ObtenerMiPerfilAsync(UsuarioId);
        var datos = await _asesores.ObtenerDatosEditablesAsync(UsuarioId);

        if (Perfil is null || datos is null)
            return RedirectToPage("/Cuenta/SerAsesor");

        Input = new InputModel
        {
            NombrePublico = datos.NombrePublico,
            Biografia = datos.Biografia,
            Especialidad = datos.Especialidad,
            AvatarUrl = datos.AvatarUrl,
            InstagramUrl = datos.InstagramUrl,
            TelegramUrl = datos.TelegramUrl,
            XUrl = datos.XUrl,
            YouTubeUrl = datos.YouTubeUrl
        };

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Perfil = await _asesores.ObtenerMiPerfilAsync(UsuarioId);
        if (Perfil is null)
            return RedirectToPage("/Cuenta/SerAsesor");

        if (!ModelState.IsValid)
            return Page();

        var resultado = await _asesores.ActualizarPerfilAsync(UsuarioId, new DatosPerfilAsesor(
            Input.NombrePublico, Input.Biografia, Input.AvatarUrl, Input.Especialidad,
            Input.InstagramUrl, Input.TelegramUrl, Input.XUrl, Input.YouTubeUrl));

        if (!resultado.Exito)
        {
            ModelState.AddModelError(string.Empty, resultado.Error!);
            return Page();
        }

        TempData["Mensaje"] = "Perfil actualizado.";
        return RedirectToPage();
    }
}