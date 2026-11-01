using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Application.Abstractions
{
    public interface IGestorRoles
    {
        Task<bool> AsignarAsesorAsync(string usuarioId);
        Task<bool> QuitarAsesorAsync(string usuarioId);
    }
}
