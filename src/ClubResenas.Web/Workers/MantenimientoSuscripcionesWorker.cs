using ClubResenas.Application.Suscripciones;

namespace ClubResenas.Web.Workers;

public class MantenimientoSuscripcionesWorker : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MantenimientoSuscripcionesWorker> _logger;

    public MantenimientoSuscripcionesWorker(
        IServiceScopeFactory scopeFactory, ILogger<MantenimientoSuscripcionesWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var temporizador = new PeriodicTimer(Intervalo);

        do
        {
            try
            {
                // Un "scope" nuevo por ejecución: los servicios Scoped (como el DbContext)
                // no pueden vivir dentro de un servicio que dura toda la aplicación
                using var scope = _scopeFactory.CreateScope();
                var mantenimiento = scope.ServiceProvider.GetRequiredService<IMantenimientoSuscripciones>();

                var resumen = await mantenimiento.EjecutarAsync(stoppingToken);

                _logger.LogInformation(
                    "Mantenimiento de suscripciones: {Vencidas} vencidas, {Descartados} intentos descartados.",
                    resumen.SuscripcionesVencidas, resumen.IntentosDescartados);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Un fallo no debe tumbar el proceso: se registra y se reintenta en el siguiente ciclo
                _logger.LogError(ex, "Falló el mantenimiento de suscripciones.");
            }
        }
        while (await temporizador.WaitForNextTickAsync(stoppingToken));
    }
}