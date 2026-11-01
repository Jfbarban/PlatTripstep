using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Application.Suscripciones
{
    public interface IMantenimientoSuscripciones
    {
        Task<ResumenMantenimiento> EjecutarAsync(CancellationToken ct = default);
    }
}
