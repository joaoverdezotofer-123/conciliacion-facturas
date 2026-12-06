namespace tesis.Backend.Infrastructure.Configuration;

/// <summary>
/// Opciones del precalentamiento del dashboard en segundo plano, enlazadas desde appsettings.json
/// (sección "Dashboard"). El servicio calcula el dashboard del rango por defecto (últimos 7 días hasta hoy)
/// poco después de arrancar y lo refresca antes de que caduque la caché, para que quien abre el sitio lo
/// encuentre ya calculado en vez de esperar varios minutos.
/// </summary>
public sealed class DashboardOptions
{
    public const string SectionName = "Dashboard";

    /// <summary>
    /// Interruptor del servicio en segundo plano. En <c>false</c> el dashboard se calcula solo cuando alguien
    /// lo abre (comportamiento anterior). Con fuentes reales, cada cálculo consulta legado, STG y ERP en solo lectura.
    /// </summary>
    public bool BackgroundRefresh { get; set; } = true;

    /// <summary>Segundos que espera tras arrancar la aplicación antes del primer cálculo.</summary>
    public int StartupDelaySeconds { get; set; } = 20;

    /// <summary>Cada cuántos minutos el servicio revisa si hace falta calcular o refrescar.</summary>
    public int CheckEveryMinutes { get; set; } = 5;

    /// <summary>
    /// Antigüedad (minutos) a partir de la cual se refresca. Debe ser menor que la duración de la caché (60 min)
    /// para que el valor no caduque entre un refresco y el siguiente.
    /// </summary>
    public int RefreshAfterMinutes { get; set; } = 50;

    /// <summary>Minutos de espera antes de reintentar cuando un cálculo falla (sin VPN, ERP caído, etc.).</summary>
    public int RetryAfterFailureMinutes { get; set; } = 3;
}
