using ClubResenas.Application.Abstractions;
using ClubResenas.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Infrastructure.Identity
{
    public class GestorRoles : IGestorRoles
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public GestorRoles(UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        public async Task<bool> AsignarAsesorAsync(string usuarioId)
        {
            var usuario = await _userManager.FindByIdAsync(usuarioId);
            if (usuario is null) return false;

            if (await _userManager.IsInRoleAsync(usuario, Roles.Asesor)) return true;

            var resultado = await _userManager.AddToRoleAsync(usuario, Roles.Asesor);
            return resultado.Succeeded;
        }

        public async Task<bool> QuitarAsesorAsync(string usuarioId)
        {
            var usuario = await _userManager.FindByIdAsync(usuarioId);
            if (usuario is null) return false;

            if (!await _userManager.IsInRoleAsync(usuario, Roles.Asesor)) return true;

            var resultado = await _userManager.RemoveFromRoleAsync(usuario, Roles.Asesor);
            return resultado.Succeeded;
        }
    }
}
