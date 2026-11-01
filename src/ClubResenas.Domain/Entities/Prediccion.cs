using System;
using System.Collections.Generic;
using System.Text;

namespace ClubResenas.Domain.Entities
{
    public class Prediccion
    {
        public int Id { get; set; }
        public int PerfilAsesorId { get; set; }
        public int? CategoriaId { get; set; }
        public string Titulo { get; set; } = default!;
        public string Resumen { get; set; } = default!;        // visible para todos (teaser)
        public string Contenido { get; set; } = default!;      // solo con acceso
        public byte? Calificacion { get; set; }                // 1 a 5
        public string? ImagenUrl { get; set; }
        public bool EsGratuita { get; set; }
        public bool Publicada { get; set; }
        public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
        public DateTime? FechaPublicacion { get; set; }

        public PerfilAsesor PerfilAsesor { get; set; } = default!;
        public Categoria? Categoria { get; set; }
    }
}
