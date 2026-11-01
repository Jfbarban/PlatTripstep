using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Application.Estadisticas
{
    public interface IEstadisticasService
    {
        /// <summary>Estadísticas públicas. null si el asesor no existe o no está aprobado.</summary>
        Task<EstadisticasAsesorDto?> ObtenerPorSlugAsync(
            string slugAsesor, DateTime? desde = null, DateTime? hasta = null, CancellationToken ct = default);

        /// <summary>Estadísticas del propio asesor. null si el usuario no tiene perfil.</summary>
        Task<EstadisticasAsesorDto?> ObtenerMiasAsync(
            string usuarioId, DateTime? desde = null, DateTime? hasta = null, CancellationToken ct = default);
    }
}
