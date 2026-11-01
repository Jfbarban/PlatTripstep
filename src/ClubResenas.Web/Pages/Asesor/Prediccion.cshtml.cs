using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ClubResenas.Application.Common;
using ClubResenas.Application.Predicciones;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ClubResenas.Web.Pages.Asesor;

public class PrediccionModel : PageModel
{
    private readonly IPrediccionesService _predicciones;
    private readonly ZonaHoraria _zona;

    public PrediccionModel(IPrediccionesService predicciones, ZonaHoraria zona)
    {
        _predicciones = predicciones;
        _zona = zona;
    }

    [BindProperty(SupportsGet = true)]
    public int? Id { get; set; }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public List<SelectListItem> Competiciones { get; private set; } = new();

    public bool EsEdicion => Id.HasValue;

    private string UsuarioId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public class InputModel
    {
        [Required(ErrorMessage = "El evento es obligatorio.")]
        [StringLength(200, MinimumLength = 3, ErrorMessage = "Debe tener entre 3 y 200 caracteres.")]
        [Display(Name = "Evento")]
        public string Evento { get; set; } = "";

        [Required(ErrorMessage = "Selecciona una competición.")]
        [Display(Name = "Competición")]
        public int? CategoriaId { get; set; }

        [Required(ErrorMessage = "Indica la fecha y la hora del evento.")]
        [Display(Name = "Fecha y hora del evento")]
        public DateTime? FechaEvento { get; set; }

        [Required(ErrorMessage = "El tipo de apuesta es obligatorio.")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Debe tener entre 3 y 100 caracteres.")]
        [Display(Name = "Tipo de apuesta")]
        public string Mercado { get; set; } = "";

        [Required(ErrorMessage = "La selección es obligatoria.")]
        [StringLength(200, MinimumLength = 2, ErrorMessage = "Debe tener entre 2 y 200 caracteres.")]
        [Display(Name = "Selección")]
        public string Seleccion { get; set; } = "";

        [Required(ErrorMessage = "La cuota es obligatoria.")]
        [Range(1.01, 1000, ErrorMessage = "La cuota debe estar entre 1.01 y 1000.")]
        [Display(Name = "Cuota")]
        public decimal? Cuota { get; set; }

        [Required(ErrorMessage = "Las unidades son obligatorias.")]
        [Range(0.1, 10, ErrorMessage = "Las unidades deben estar entre 0.1 y 10.")]
        [Display(Name = "Unidades")]
        public decimal? Unidades { get; set; }

        [StringLength(5000, ErrorMessage = "Máximo 5.000 caracteres.")]
        [Display(Name = "Análisis")]
        public string? Analisis { get; set; }

        [Display(Name = "Predicción gratuita (visible para todos)")]
        public bool EsGratuita { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        await CargarCompeticionesAsync();

        if (Id is null)
            return Page();

        var p = await _predicciones.ObtenerParaEditarAsync(UsuarioId, Id.Value);
        if (p is null)
            return NotFound();

        if (p.Publicada)
        {
            TempData["Error"] = "Una predicción publicada no se puede editar.";
            return RedirectToPage("Index");
        }

        Input = new InputModel
        {
            Evento = p.Evento,
            CategoriaId = p.CategoriaId,
            FechaEvento = _zona.ALocal(p.FechaEvento),
            Mercado = p.Mercado,
            Seleccion = p.Seleccion,
            Cuota = p.Cuota,
            Unidades = p.Unidades,
            Analisis = p.Analisis,
            EsGratuita = p.EsGratuita
        };

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await CargarCompeticionesAsync();

        if (!ModelState.IsValid)
            return Page();

        var datos = new DatosPrediccion(
            Input.Evento, Input.CategoriaId!.Value, _zona.AUtc(Input.FechaEvento!.Value),
            Input.Mercado, Input.Seleccion, Input.Cuota!.Value, Input.Unidades!.Value,
            Input.Analisis, Input.EsGratuita);

        string? error;
        if (Id is null)
        {
            var creada = await _predicciones.CrearAsync(UsuarioId, datos);
            error = creada.Error;
        }
        else
        {
            var editada = await _predicciones.EditarBorradorAsync(UsuarioId, Id.Value, datos);
            error = editada.Error;
        }

        if (error is not null)
        {
            ModelState.AddModelError(string.Empty, error);
            return Page();
        }

        TempData["Mensaje"] = EsEdicion
            ? "Borrador actualizado."
            : "Borrador guardado. Revísalo y publícalo cuando estés listo.";

        return RedirectToPage("Index");
    }

    private async Task CargarCompeticionesAsync()
    {
        var categorias = await _predicciones.ListarCategoriasAsync();
        Competiciones = categorias
            .Select(c => new SelectListItem(c.Nombre, c.Id.ToString()))
            .ToList();
    }
}