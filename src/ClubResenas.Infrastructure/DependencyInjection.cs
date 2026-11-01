using ClubResenas.Application.Abstractions;
using ClubResenas.Application.Suscripciones;
using ClubResenas.Infrastructure.Identity;
using ClubResenas.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ClubResenas.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services, IConfiguration config)
        {
            services.AddDbContext<AppDbContext>(opt =>
                opt.UseSqlServer(config.GetConnectionString("Default")));

            services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

            services.AddDefaultIdentity<ApplicationUser>(opt =>
            {
                opt.SignIn.RequireConfirmedAccount = false;   // luego lo activamos con correo
                opt.Password.RequiredLength = 8;
            })
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<AppDbContext>();

            services.AddScoped<IGestorRoles, GestorRoles>();

            services.AddScoped<IDirectorioUsuarios, DirectorioUsuarios>();

            services.AddScoped<IMantenimientoSuscripciones, MantenimientoSuscripciones>();

            return services;
        }
    }
}
