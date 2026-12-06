using tesis.Backend.Application.DTOs;

namespace tesis.Backend.Application.Interfaces;

/// <summary>Caso de uso de agregación de indicadores para el dashboard principal.</summary>
public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(string? legacySystemCode, string? businessUnitCode,
        DateOnly? dateFrom, DateOnly? dateTo, CancellationToken cancellationToken = default);

    /// <summary>
    /// Recalcula el dashboard y reemplaza el valor en caché; mientras tanto se sigue sirviendo el anterior.
    /// Lo usa el servicio en segundo plano para que el dashboard esté siempre listo.
    /// </summary>
    Task<DashboardSummaryDto> RefreshSummaryAsync(string? legacySystemCode, string? businessUnitCode,
        DateOnly? dateFrom, DateOnly? dateTo, CancellationToken cancellationToken = default);
}
