using ClubResenas.Application.Common;
using ClubResenas.Domain.Entities;
using ClubResenas.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Infrastructure.Persistence
{
    public static class DbSeeder
    {
        public static async Task SeedRolesAsync(IServiceProvider services)
        {
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

            foreach (var rol in new[] { Roles.Administrador, Roles.Asesor })
            {
                if (!await roleManager.RoleExistsAsync(rol))
                    await roleManager.CreateAsync(new IdentityRole(rol));
            }
        }

        public static async Task SeedCategoriasAsync(AppDbContext db)
        {
            if (await db.Categorias.AnyAsync())
                return;

            var nombres = new[]
                {
                    "Fútbol - Liga MX", "Fútbol - Champions League", "Fútbol - LaLiga", "Fútbol - Premier League",
                    "NFL", "NBA", "MLB", "Tenis", "Boxeo y UFC", "Otros deportes"
                };

            db.Categorias.AddRange(nombres.Select(n => new Categoria
            {
                Nombre = n,
                Slug = SlugHelper.Generar(n)
            }));

            await db.SaveChangesAsync();
        }

        public static async Task SeedAdminAsync(IServiceProvider services, IConfiguration config)
        {
            var email = config["Admin:Email"];
            var password = config["Admin:Password"];

            // Sin datos configurados no se crea nada (por ejemplo, en un servidor sin esos secretos)
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
                return;

            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

            var admin = await userManager.FindByEmailAsync(email);
            if (admin is null)
            {
                admin = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    NombreCompleto = "Administrador"
                };

                var resultado = await userManager.CreateAsync(admin, password);
                if (!resultado.Succeeded)
                {
                    var errores = string.Join("; ", resultado.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"No se pudo crear el administrador: {errores}");
                }
            }

            if (!await userManager.IsInRoleAsync(admin, Roles.Administrador))
                await userManager.AddToRoleAsync(admin, Roles.Administrador);
        }
    }
}
