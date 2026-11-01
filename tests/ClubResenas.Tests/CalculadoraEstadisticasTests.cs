using ClubResenas.Application.Estadisticas;
using ClubResenas.Domain.Enums;

namespace ClubResenas.Tests;

public class CalculadoraEstadisticasTests
{
    private static readonly DateTime Inicio = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    private static FilaEstadistica Fila(int id, int dia, ResultadoPrediccion resultado,
        decimal cuota = 2m, decimal unidades = 1m) =>
        new(id, Inicio.AddDays(dia), resultado, cuota, unidades);

    // G = ganada, P = perdida, N = nula; una por día, de la más antigua a la más reciente
    private static List<FilaEstadistica> Secuencia(string letras) =>
        letras.Select((letra, i) => Fila(i + 1, i + 1, letra switch
        {
            'G' => ResultadoPrediccion.Ganada,
            'P' => ResultadoPrediccion.Perdida,
            _ => ResultadoPrediccion.Nula
        })).ToList();

    [Fact]
    public void SinPredicciones_TodoEnCero_YSinPorcentajes()
    {
        var e = CalculadoraEstadisticas.Calcular(new List<FilaEstadistica>());

        Assert.Equal(0, e.Publicadas);
        Assert.Null(e.Efectividad);
        Assert.Null(e.Rendimiento);
        Assert.Equal(0m, e.UnidadesApostadas);
        Assert.Equal(0, e.RachaActual);
        Assert.Empty(e.UltimosResultados);
    }

    [Fact]
    public void Efectividad_IgnoraNulasAnuladasYPendientes()
    {
        var filas = new List<FilaEstadistica>
        {
            Fila(1, 1, ResultadoPrediccion.Ganada),
            Fila(2, 2, ResultadoPrediccion.Ganada),
            Fila(3, 3, ResultadoPrediccion.Perdida),
            Fila(4, 4, ResultadoPrediccion.Nula),
            Fila(5, 5, ResultadoPrediccion.Anulada),
            Fila(6, 6, ResultadoPrediccion.Pendiente)
        };

        var e = CalculadoraEstadisticas.Calcular(filas);

        Assert.Equal(6, e.Publicadas);
        Assert.Equal(2, e.Ganadas);
        Assert.Equal(1, e.Perdidas);
        Assert.Equal(1, e.Nulas);
        Assert.Equal(1, e.Anuladas);
        Assert.Equal(1, e.Pendientes);
        Assert.Equal<decimal?>(66.67m, e.Efectividad);   // 2 de 3 decididas
    }

    [Fact]
    public void Rendimiento_CalculaLaGananciaEnUnidades()
    {
        var filas = new List<FilaEstadistica>
        {
            Fila(1, 1, ResultadoPrediccion.Ganada, cuota: 2.00m, unidades: 1m),   // +1
            Fila(2, 2, ResultadoPrediccion.Perdida, unidades: 1m),                // -1
            Fila(3, 3, ResultadoPrediccion.Ganada, cuota: 1.50m, unidades: 2m)    // +1
        };

        var e = CalculadoraEstadisticas.Calcular(filas);

        Assert.Equal(4m, e.UnidadesApostadas);
        Assert.Equal(1m, e.GananciaUnidades);
        Assert.Equal<decimal?>(25m, e.Rendimiento);
    }

    [Fact]
    public void UnaNula_NoCuentaComoApostadaNiComoGanancia()
    {
        var filas = new List<FilaEstadistica>
        {
            Fila(1, 1, ResultadoPrediccion.Ganada, cuota: 2m, unidades: 1m),
            Fila(2, 2, ResultadoPrediccion.Nula, unidades: 5m)
        };

        var e = CalculadoraEstadisticas.Calcular(filas);

        Assert.Equal(1m, e.UnidadesApostadas);
        Assert.Equal(1m, e.GananciaUnidades);
        Assert.Equal<decimal?>(100m, e.Rendimiento);
    }

    [Fact]
    public void SoloPerdidas_RendimientoEsMenos100_YEfectividadCero()
    {
        var filas = new List<FilaEstadistica>
        {
            Fila(1, 1, ResultadoPrediccion.Perdida, unidades: 1m),
            Fila(2, 2, ResultadoPrediccion.Perdida, unidades: 2m)
        };

        var e = CalculadoraEstadisticas.Calcular(filas);

        Assert.Equal(-3m, e.GananciaUnidades);
        Assert.Equal<decimal?>(-100m, e.Rendimiento);
        Assert.Equal<decimal?>(0m, e.Efectividad);
    }

    [Theory]
    [InlineData("", 0, 0)]
    [InlineData("G", 1, 1)]
    [InlineData("PPG", 1, 1)]
    [InlineData("GGPP", -2, 2)]
    [InlineData("GPGGG", 3, 3)]
    [InlineData("GGGPG", 1, 3)]
    [InlineData("GGNG", 3, 3)]    // la nula no rompe la racha
    public void Rachas_SeCalculanEnOrdenCronologico(string secuencia, int racha, int mejor)
    {
        var e = CalculadoraEstadisticas.Calcular(Secuencia(secuencia));

        Assert.Equal(racha, e.RachaActual);
        Assert.Equal(mejor, e.MejorRachaGanadora);
    }

    [Fact]
    public void UltimosResultados_SonLos10MasRecientes_ElMasNuevoPrimero()
    {
        var filas = Secuencia("GGGGGGGGGGGP");                      // 11 ganadas y una perdida reciente
        filas.Add(Fila(99, 99, ResultadoPrediccion.Pendiente));     // una pendiente: no cuenta

        var e = CalculadoraEstadisticas.Calcular(filas);

        Assert.Equal(10, e.UltimosResultados.Count);
        Assert.Equal(ResultadoPrediccion.Perdida, e.UltimosResultados[0]);
        Assert.All(e.UltimosResultados.Skip(1), r => Assert.Equal(ResultadoPrediccion.Ganada, r));
    }

    [Fact]
    public void ElOrdenSeBasaEnLaFechaDelEvento_NoEnElOrdenDeLlegada()
    {
        // Llegan desordenadas: cronológicamente son G (día 1), G (día 2), P (día 3)
        var filas = new List<FilaEstadistica>
        {
            Fila(1, 3, ResultadoPrediccion.Perdida),
            Fila(2, 1, ResultadoPrediccion.Ganada),
            Fila(3, 2, ResultadoPrediccion.Ganada)
        };

        var e = CalculadoraEstadisticas.Calcular(filas);

        Assert.Equal(-1, e.RachaActual);
        Assert.Equal(2, e.MejorRachaGanadora);
    }
}
