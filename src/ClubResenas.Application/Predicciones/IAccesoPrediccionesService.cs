using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Application.Predicciones
{
    public interface IAccesoPrediccionesService
    {
        /// <param name="usuarioId">null si el visitante no ha iniciado sesión.</param>
        Task<ResultadoAcceso> VerificarAsync(
            int prediccionId, string? usuarioId, bool esAdministrador, CancellationToken ct = default);
    }
}
