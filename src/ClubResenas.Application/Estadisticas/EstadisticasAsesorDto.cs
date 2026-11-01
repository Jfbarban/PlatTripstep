using ClubResenas.Domain.Enums;

namespace ClubResenas.Application.Estadisticas;

/// <summary>Una predicción publicada, reducida a lo necesario para calcular.</summary>
public record FilaEstadistica(
    int Id, DateTime FechaEvento, ResultadoPrediccion Resultado, decimal Cuota, decimal Unidades);

public record EstadisticasAsesorDto(
    int Publicadas, int Ganadas, int Perdidas, int Nulas, int Pendientes, int Anuladas,
    decimal? Efectividad,          // null si aún no hay ganadas ni perdidas
    decimal UnidadesApostadas,
    decimal GananciaUnidades,
    decimal? Rendimiento,          // null si aún no hay unidades apostadas
    int RachaActual,               // + ganadas seguidas, − perdidas seguidas
    int MejorRachaGanadora,
    List<ResultadoPrediccion> UltimosResultados);