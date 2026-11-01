using ClubResenas.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Application.Abstractions
{
    public interface IAppDbContext
    {
        DbSet<PerfilAsesor> PerfilesAsesor { get; }
        DbSet<Plan> Planes { get; }
        DbSet<Suscripcion> Suscripciones { get; }
        DbSet<Pago> Pagos { get; }
        DbSet<Categoria> Categorias { get; }
        DbSet<Prediccion> Predicciones { get; }

        Task<int> SaveChangesAsync(CancellationToken ct = default);
    }
}
