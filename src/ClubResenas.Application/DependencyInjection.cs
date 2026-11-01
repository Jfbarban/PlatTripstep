using ClubResenas.Application.Asesores;
using ClubResenas.Application.Estadisticas;
using ClubResenas.Application.Planes;
using ClubResenas.Application.Predicciones;
using ClubResenas.Application.Suscripciones;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Application
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddApplication(this IServiceCollection services)
        {
            services.AddSingleton(TimeProvider.System);

            services.AddScoped<IAccesoPrediccionesService, AccesoPrediccionesService>();

            services.AddScoped<IAsesoresService, AsesoresService>();

            services.AddScoped<IPlanesService, PlanesService>();

            services.AddScoped<ISuscripcionesService, SuscripcionesService>();

            services.AddScoped<IMantenimientoSuscripciones, MantenimientoSuscripciones>();

            services.AddScoped<IPrediccionesService, PrediccionesService>();

            services.AddScoped<IEstadisticasService, EstadisticasService>();

            return services;
        }
    }
}
