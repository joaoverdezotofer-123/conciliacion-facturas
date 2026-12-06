using Microsoft.Extensions.Options;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Infrastructure.Configuration;

namespace tesis.Backend.Infrastructure.BackgroundJobs;

/// <summary>
/// Servicio en segundo plano que mantiene calculado el dashboard del rango por defecto. Calcula al arrancar
/// y refresca cuando el valor en caché tiene <see cref="DashboardOptions.RefreshAfterMinutes"/> minutos o más
/// (o cuando cambió el día, porque el rango "últimos 7 días hasta hoy" se desplaza). Es de solo lectura: usa las
/// mismas consultas que el dashboard. Un fallo (por ejemplo, sin VPN) se registra y se reintenta sin afectar al resto de la aplicación.
/// </summary>
public sealed class DashboardWarmupService(
    IServiceScopeFactory scopeFactory,
    IOptions<DashboardOptions> options,
    ILogger<DashboardWarmupService> logger) : BackgroundService
{
    private readonly DashboardOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(Math.Max(0, _options.StartupDelaySeconds)), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                var wait = TimeSpan.FromMinutes(Math.Max(1, _options.CheckEveryMinutes));

                try
                {
                    await WarmOnceAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    wait = TimeSpan.FromMinutes(Math.Max(1, _options.RetryAfterFailureMinutes));
                    logger.LogWarning(ex, "No se pudo precalentar el dashboard; se reintenta en {Minutes} min.", wait.TotalMinutes);
                }

                await Task.Delay(wait, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Apagado normal de la aplicación.
        }
    }

    private async Task WarmOnceAsync(CancellationToken cancellationToken)
    {
        // Un alcance por ciclo: los servicios de la aplicación son "scoped" y no deben vivir en un singleton.
        using var scope = scopeFactory.CreateScope();
        var dashboard = scope.ServiceProvider.GetRequiredService<IDashboardService>();

        // Devuelve el valor en caché al instante o, si no hay (arranque, cambio de día, caché vencida), lo calcula.
        var firstLoad = DateTime.UtcNow;
        var current = await dashboard.GetSummaryAsync(null, null, null, null, cancellationToken);
        var firstLoadSeconds = (DateTime.UtcNow - firstLoad).TotalSeconds;
        if (firstLoadSeconds > 5)
        {
            logger.LogInformation(
                "Dashboard calculado en segundo plano ({From} a {To}, {Total} documentos, {Seconds:F0} s).",
                current.DateFrom, current.DateTo, current.GeneratedInLegacy, firstLoadSeconds);
        }

        var age = current.LastErpSync is { } computedAt ? DateTime.UtcNow - computedAt : TimeSpan.MaxValue;
        if (age < TimeSpan.FromMinutes(Math.Max(1, _options.RefreshAfterMinutes)))
        {
            return;
        }

        var started = DateTime.UtcNow;
        var refreshed = await dashboard.RefreshSummaryAsync(null, null, null, null, cancellationToken);
        logger.LogInformation(
            "Dashboard refrescado en segundo plano ({From} a {To}, {Total} documentos, {Seconds:F0} s).",
            refreshed.DateFrom, refreshed.DateTo, refreshed.GeneratedInLegacy, (DateTime.UtcNow - started).TotalSeconds);
    }
}
