using ClubResenas.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Application.Suscripciones
{
    public record SuscripcionDto(
    int Id,
    string Asesor,
    string SlugAsesor,
    string Plan,
    EstadoSuscripcion Estado,
    DateTime FechaVencimiento,
    bool TieneAcceso);
}
