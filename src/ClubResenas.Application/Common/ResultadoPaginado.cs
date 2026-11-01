namespace ClubResenas.Application.Common;

public record ResultadoPaginado<T>(List<T> Items, int Total, int Pagina, int TamanoPagina)
{
    public int TotalPaginas => (int)Math.Ceiling(Total / (double)TamanoPagina);
}