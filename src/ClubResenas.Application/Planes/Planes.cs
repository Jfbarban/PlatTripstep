using ClubResenas.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Application.Planes
{
    public record PlanDto(
    int Id,
    string Nombre,
    string? Descripcion,
    decimal Precio,
    string Moneda,
    PeriodicidadPlan Periodicidad,
    bool Activo);
}
