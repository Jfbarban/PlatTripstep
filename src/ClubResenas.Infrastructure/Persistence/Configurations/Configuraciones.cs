using ClubResenas.Domain.Entities;
using ClubResenas.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Infrastructure.Persistence.Configurations
{
    public class PerfilAsesorConfig : IEntityTypeConfiguration<PerfilAsesor>
    {
        public void Configure(EntityTypeBuilder<PerfilAsesor> b)
        {
            b.Property(x => x.NombrePublico).HasMaxLength(100).IsRequired();
            b.Property(x => x.Slug).HasMaxLength(100).IsRequired();
            b.Property(x => x.Biografia).HasMaxLength(1000);
            b.Property(x => x.AvatarUrl).HasMaxLength(500);
            b.Property(x => x.Estado).HasConversion<int>();

            b.Property(x => x.Especialidad).HasMaxLength(100);
            b.Property(x => x.InstagramUrl).HasMaxLength(300);
            b.Property(x => x.TelegramUrl).HasMaxLength(300);
            b.Property(x => x.XUrl).HasMaxLength(300);
            b.Property(x => x.YouTubeUrl).HasMaxLength(300);

            b.HasIndex(x => x.Slug).IsUnique();
            b.HasIndex(x => x.UsuarioId).IsUnique();   // un usuario, un perfil de asesor

            b.HasOne<ApplicationUser>()
             .WithMany()
             .HasForeignKey(x => x.UsuarioId)
             .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class PlanConfig : IEntityTypeConfiguration<Plan>
    {
        public void Configure(EntityTypeBuilder<Plan> b)
        {
            b.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            b.Property(x => x.Descripcion).HasMaxLength(500);
            b.Property(x => x.Precio).HasPrecision(10, 2);
            b.Property(x => x.Moneda).HasMaxLength(3).IsRequired();
            b.Property(x => x.Periodicidad).HasConversion<int>();

            b.HasOne(x => x.PerfilAsesor)
             .WithMany(p => p.Planes)
             .HasForeignKey(x => x.PerfilAsesorId)
             .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class SuscripcionConfig : IEntityTypeConfiguration<Suscripcion>
    {
        public void Configure(EntityTypeBuilder<Suscripcion> b)
        {
            b.Property(x => x.Estado).HasConversion<int>();

            // Consulta clave: "¿este usuario tiene acceso a este asesor?"
            b.HasIndex(x => new { x.SuscriptorId, x.PerfilAsesorId, x.Estado });

            // Restrict en ambos para evitar múltiples rutas de cascada en SQL Server
            b.HasOne(x => x.Plan)
             .WithMany()
             .HasForeignKey(x => x.PlanId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(x => x.PerfilAsesor)
             .WithMany()
             .HasForeignKey(x => x.PerfilAsesorId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<ApplicationUser>()
             .WithMany()
             .HasForeignKey(x => x.SuscriptorId)
             .OnDelete(DeleteBehavior.Restrict);
        }
    }

    public class PagoConfig : IEntityTypeConfiguration<Pago>
    {
        public void Configure(EntityTypeBuilder<Pago> b)
        {
            b.Property(x => x.Monto).HasPrecision(10, 2);
            b.Property(x => x.Moneda).HasMaxLength(3).IsRequired();
            b.Property(x => x.Estado).HasConversion<int>();
            b.Property(x => x.ReferenciaProveedor).HasMaxLength(200);

            b.HasIndex(x => x.ReferenciaProveedor);    // para localizar pagos desde webhooks

            b.HasOne(x => x.Suscripcion)
             .WithMany(s => s.Pagos)
             .HasForeignKey(x => x.SuscripcionId)
             .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class CategoriaConfig : IEntityTypeConfiguration<Categoria>
    {
        public void Configure(EntityTypeBuilder<Categoria> b)
        {
            b.Property(x => x.Nombre).HasMaxLength(80).IsRequired();
            b.Property(x => x.Slug).HasMaxLength(80).IsRequired();
            b.HasIndex(x => x.Slug).IsUnique();
        }
    }

    public class PrediccionConfig : IEntityTypeConfiguration<Prediccion>
    {
        public void Configure(EntityTypeBuilder<Prediccion> b)
        {
            b.Property(x => x.Evento).HasMaxLength(200).IsRequired();
            b.Property(x => x.Mercado).HasMaxLength(100).IsRequired();
            b.Property(x => x.Seleccion).HasMaxLength(200).IsRequired();
            b.Property(x => x.Analisis).HasMaxLength(5000);
            b.Property(x => x.Cuota).HasPrecision(6, 2);
            b.Property(x => x.Unidades).HasPrecision(5, 2);
            b.Property(x => x.Resultado).HasConversion<int>();

            b.HasIndex(x => new { x.PerfilAsesorId, x.Publicada, x.FechaEvento });

            b.HasOne(x => x.PerfilAsesor)
             .WithMany(p => p.Predicciones)
             .HasForeignKey(x => x.PerfilAsesorId)
             .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(x => x.Categoria)
             .WithMany(c => c.Predicciones)
             .HasForeignKey(x => x.CategoriaId)
             .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
