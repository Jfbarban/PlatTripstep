using ClubResenas.Application.Common;
using ClubResenas.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Application.Asesores
{
    public interface IAsesoresService
    {
        Task<Resultado<int>> SolicitarPerfilAsync(
            string usuarioId, string nombrePublico, string? biografia, CancellationToken ct = default);

        Task<Resultado> AprobarAsync(int perfilId, CancellationToken ct = default);

        Task<Resultado> SuspenderAsync(int perfilId, CancellationToken ct = default);

        Task<PerfilAsesorDto?> ObtenerMiPerfilAsync(string usuarioId, CancellationToken ct = default);

        /// <param name="estado">null para listarlos todos.</param>
        Task<List<PerfilAsesorDto>> ListarAsync(EstadoAsesor? estado, CancellationToken ct = default);

        Task<DatosPerfilAsesor?> ObtenerDatosEditablesAsync(string usuarioId, CancellationToken ct = default);

        Task<Resultado> ActualizarPerfilAsync(string usuarioId, DatosPerfilAsesor datos, CancellationToken ct = default);

        Task<ResultadoPaginado<AsesorCatalogoDto>> ListarCatalogoAsync(FiltroCatalogo filtro, CancellationToken ct = default);

        Task<AsesorPublicoDto?> ObtenerPublicoPorSlugAsync(string slug, CancellationToken ct = default);

    }
}
