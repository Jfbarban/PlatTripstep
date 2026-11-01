using ClubResenas.Application.Common;
using ClubResenas.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Application.Planes
{
    public interface IPlanesService
    {
        Task<Resultado<int>> CrearAsync(string usuarioId, string nombre, string? descripcion,
            decimal precio, PeriodicidadPlan periodicidad, CancellationToken ct = default);

        Task<Resultado> EditarAsync(string usuarioId, int planId, string nombre, string? descripcion,
            decimal precio, CancellationToken ct = default);

        Task<Resultado> EstablecerActivoAsync(string usuarioId, int planId, bool activo,
            CancellationToken ct = default);

        Task<Resultado> EliminarAsync(string usuarioId, int planId, CancellationToken ct = default);

        /// <summary>Planes visibles al público: activos y de un asesor aprobado.</summary>
        Task<List<PlanDto>> ListarPublicosAsync(string slugAsesor, CancellationToken ct = default);

        /// <summary>Todos los planes del asesor, incluidos los desactivados.</summary>
        Task<List<PlanDto>> ListarMisPlanesAsync(string usuarioId, CancellationToken ct = default);
    }
}
