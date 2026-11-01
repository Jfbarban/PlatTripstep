using ClubResenas.Application.Abstractions;
using ClubResenas.Domain.Entities;
using ClubResenas.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Infrastructure.Persistence
{
    public class AppDbContext : IdentityDbContext<ApplicationUser>, IAppDbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<PerfilAsesor> PerfilesAsesor => Set<PerfilAsesor>();
        public DbSet<Plan> Planes => Set<Plan>();
        public DbSet<Suscripcion> Suscripciones => Set<Suscripcion>();
        public DbSet<Pago> Pagos => Set<Pago>();
        public DbSet<Categoria> Categorias => Set<Categoria>();
        public DbSet<Prediccion> Predicciones => Set<Prediccion>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        }
    }
}
