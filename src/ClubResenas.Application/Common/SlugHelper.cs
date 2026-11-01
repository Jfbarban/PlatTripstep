using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ClubResenas.Application.Common
{
    public static class SlugHelper
    {
        public static string Generar(string texto)
        {
            // Separa letras de sus acentos (ñ → n + ~) y descarta los acentos
            var descompuesto = texto.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var c in descompuesto)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            }

            var limpio = sb.ToString().ToLowerInvariant();
            limpio = Regex.Replace(limpio, "[^a-z0-9]+", "-").Trim('-');

            return limpio.Length > 0 ? limpio : "asesor";
        }
    }
}
