using Microsoft.AspNetCore.Identity;
using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Infrastructure.Identity
{
    public class ApplicationUser : IdentityUser
    {
        public string? NombreCompleto { get; set; }
        public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;
    }
}
