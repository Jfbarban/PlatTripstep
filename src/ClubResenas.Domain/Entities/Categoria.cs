using ClubResenas.Domain.Enums;

namespace ClubResenas.Domain.Entities
{
    public class Categoria
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = default!;
        public string Slug { get; set; } = default!;

        public ICollection<Prediccion> Predicciones { get; set; } = new List<Prediccion>();
    }
}
