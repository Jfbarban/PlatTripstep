using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ClubResenas.Application.Common;
using ClubResenas.Application.Planes;
using ClubResenas.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ClubResenas.Web.Pages.Asesor;

public class MembresiasModel : PageModel
{
    private readonly IPlanesService _planes;

    public MembresiasModel(IPlanesService planes)
    {
        _planes = planes;
    }

    public List<PlanDto> Planes { get; private set; } = new();

    [BindProperty(SupportsGet = true)]
    public int? Editar { get; set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool EsEdicion => Input.Id.HasValue;

    private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public class InputModel
    {
        public int? Id { get; set; }

        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Debe tener entre 3 y 100 caracteres.")]
        [Display(Name = "Nombre")]
        public string Nombre { get; set; } = "";

        [StringLength(500, ErrorMessage = "Máximo 500 caracteres.")]
        [Display(Name = "Qué incluye")]
        public string? Descripcion { get; set; }

        [Required(ErrorMessage = "El precio es obligatorio.")]
        [Range(10, 100000, ErrorMessage = "El precio debe estar entre 10 y 100,000.")]
        [Display(Name = "Precio (MXN)")]
        public decimal? Precio { get; set; }

        [Display(Name = "Duración")]
        public PeriodicidadPlan Periodicidad { get; set; } = PeriodicidadPlan.Mensual;
    }

    public async Task OnGetAsync()
    {
        await CargarAsync();

        var plan = Editar is int id ? Planes.FirstOrDefault(p => p.Id == id) : null;
        if (plan is not null)
        {
            Input = new InputModel
            {
                Id = plan.Id,
                Nombre = plan.Nombre,
                Descripcion = plan.Descripcion,
                Precio = plan.Precio,
                Periodicidad = plan.Periodicidad
            };
        }
    }

    public async Task<IActionResult> OnPostGuardarAsync()
    {
        await CargarAsync();

        if (!ModelState.IsValid)
            return Page();

        string? error;
        if (Input.Id is int id)
        {
            var r = await _planes.EditarAsync(UsuarioId, id, Input.Nombre, Input.Descripcion, Input.Precio!.Value);
            error = r.Error;
        }
        else
        {
            var r = await _planes.CrearAsync(
                UsuarioId, Input.Nombre, Input.Descripcion, Input.Precio!.Value, Input.Periodicidad);
            error = r.Error;
        }

        if (error is not null)
        {
            ModelState.AddModelError(string.Empty, error);
            return Page();
        }

        TempData["Mensaje"] = Input.Id is null ? "Membresía creada." : "Membresía actualizada.";
        return RedirectToPage();
    }

    public Task<IActionResult> OnPostActivoAsync(int id, bool activo) =>
        EjecutarAsync(() => _planes.EstablecerActivoAsync(UsuarioId, id, activo),
            activo ? "Membresía activada." : "Membresía desactivada.");

    public Task<IActionResult> OnPostEliminarAsync(int id) =>
        EjecutarAsync(() => _planes.EliminarAsync(UsuarioId, id), "Membresía eliminada.");

    private async Task<IActionResult> EjecutarAsync(Func<Task<Resultado>> accion, string mensajeOk)
    {
        var resultado = await accion();

        if (resultado.Exito)
            TempData["Mensaje"] = mensajeOk;
        else
            TempData["Error"] = resultado.Error;

        return RedirectToPage();
    }

    private async Task CargarAsync()
    {
        Planes = await _planes.ListarMisPlanesAsync(UsuarioId);
    }
}