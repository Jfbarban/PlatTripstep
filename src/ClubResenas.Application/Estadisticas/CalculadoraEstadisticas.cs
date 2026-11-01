using ClubResenas.Domain.Enums;
using static ClubResenas.Domain.Enums.ResultadoPrediccion;

namespace ClubResenas.Application.Estadisticas;

public static class CalculadoraEstadisticas
{
    public static EstadisticasAsesorDto Calcular(IReadOnlyCollection<FilaEstadistica> filas)
    {
        var ganadas = filas.Count(f => f.Resultado == Ganada);
        var perdidas = filas.Count(f => f.Resultado == Perdida);
        var totalDecididas = ganadas + perdidas;

        // Unidades en juego: solo ganadas y perdidas (una nula devuelve la apuesta)
        var apostadas = filas.Where(f => f.Resultado is Ganada or Perdida).Sum(f => f.Unidades);

        var gananciaDeLasGanadas = filas
            .Where(f => f.Resultado == Ganada)
            .Sum(f => f.Unidades * (f.Cuota - 1m));
        var perdidoEnLasPerdidas = filas
            .Where(f => f.Resultado == Perdida)
            .Sum(f => f.Unidades);
        var ganancia = gananciaDeLasGanadas - perdidoEnLasPerdidas;

        decimal? efectividad = totalDecididas == 0
            ? null
            : decimal.Round(ganadas * 100m / totalDecididas, 2);

        decimal? rendimiento = apostadas == 0
            ? null
            : decimal.Round(ganancia * 100m / apostadas, 2);

        // Orden cronológico por fecha del evento (no por orden de llegada)
        var cronologicas = filas
            .Where(f => f.Resultado is Ganada or Perdida or Nula)
            .OrderBy(f => f.FechaEvento).ThenBy(f => f.Id)
            .ToList();

        var ultimos = cronologicas
            .Skip(Math.Max(0, cronologicas.Count - 10))
            .Select(f => f.Resultado)
            .Reverse()
            .ToList();

        // Las rachas ignoran las nulas
        var decididas = cronologicas.Where(f => f.Resultado != Nula).ToList();

        var rachaActual = 0;
        if (decididas.Count > 0)
        {
            var ultima = decididas[^1].Resultado;
            var largo = 0;
            for (var i = decididas.Count - 1; i >= 0 && decididas[i].Resultado == ultima; i--)
                largo++;

            rachaActual = ultima == Ganada ? largo : -largo;
        }

        int mejorRacha = 0, enCurso = 0;
        foreach (var f in decididas)
        {
            enCurso = f.Resultado == Ganada ? enCurso + 1 : 0;
            mejorRacha = Math.Max(mejorRacha, enCurso);
        }

        return new EstadisticasAsesorDto(
            filas.Count,
            ganadas, perdidas,
            filas.Count(f => f.Resultado == Nula),
            filas.Count(f => f.Resultado == Pendiente),
            filas.Count(f => f.Resultado == Anulada),
            efectividad,
            decimal.Round(apostadas, 2),
            decimal.Round(ganancia, 2),
            rendimiento,
            rachaActual, mejorRacha, ultimos);
    }
}