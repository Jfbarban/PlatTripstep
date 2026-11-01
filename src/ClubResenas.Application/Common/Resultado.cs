using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Application.Common
{
    public record Resultado(bool Exito, string? Error = null)
    {
        public static Resultado Ok() => new(true);
        public static Resultado Falla(string error) => new(false, error);
    }

    public record Resultado<T>(bool Exito, T? Valor, string? Error)
    {
        public static Resultado<T> Ok(T valor) => new(true, valor, null);
        public static Resultado<T> Falla(string error) => new(false, default, error);
    }
}
