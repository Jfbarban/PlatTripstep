using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Application.Predicciones
{
    public enum MotivoAcceso
    {
        PrediccionNoEncontrada,   // no existe o no está publicada (y no es del autor)
        Gratuita,
        EsAutor,
        EsAdministrador,
        SuscripcionActiva,
        RequiereSuscripcion
    }

    public record ResultadoAcceso(MotivoAcceso Motivo)
    {
        public bool Permitido => Motivo is
            MotivoAcceso.Gratuita or
            MotivoAcceso.EsAutor or
            MotivoAcceso.EsAdministrador or
            MotivoAcceso.SuscripcionActiva;
    }
}
