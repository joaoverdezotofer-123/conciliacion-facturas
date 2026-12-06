using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Application.Models;
using tesis.Backend.Common.Concurrency;
using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Application.Services;

/// <summary>
/// Agrega las facturas de las unidades de negocio de los sistemas legados activos en el rango
/// indicado (por defecto, los últimos 7 días hasta hoy). Las unidades se consultan con paralelismo acotado
/// (<see cref="MaxConcurrentBusinessUnits"/>); cada una usa su propio alcance de inyección de dependencias porque
/// el contexto de base de datos de la petición no admite uso concurrente. Resultado cacheado 60 min.
/// Un servicio en segundo plano lo precalienta y lo refresca (<see cref="RefreshSummaryAsync"/>) para que
/// quien abre el dashboard normalmente lo encuentre ya calculado.
/// </summary>
public sealed class DashboardService(
    ILegacySystemRepository legacySystemRepository,
    IBusinessUnitRepository businessUnitRepository,
    IServiceScopeFactory scopeFactory,
    IMemoryCache memoryCache) : IDashboardService
{
    private const int CacheDurationMinutes = 60;
    private const int DefaultRangeDays = 7;

    /// <summary>
    /// Unidades de negocio consultadas a la vez. Cada una ya lanza sus propias consultas remotas en paralelo
    /// (legado, STG, ERP y errores); 2 reduce el tiempo total sin saturar al legado ni al ERP.
    /// </summary>
    private const int MaxConcurrentBusinessUnits = 2;

    /// <summary>Si ya hay un cálculo reciente (menos de esto), un refresco no lo repite.</summary>
    private static readonly TimeSpan MinRefreshAge = TimeSpan.FromMinutes(5);

    /// <summary>Evita calcular dos veces el mismo dashboard cuando coinciden el servicio de fondo y una petición.</summary>
    private static readonly KeyedAsyncLock ComputeLock = new();

    public async Task<DashboardSummaryDto> GetSummaryAsync(string? legacySystemCode, string? businessUnitCode,
        DateOnly? dateFrom, DateOnly? dateTo, CancellationToken cancellationToken = default)
    {
        var (rangeStart, rangeEnd) = ResolveRange(dateFrom, dateTo);
        var cacheKey = CacheKey(legacySystemCode, businessUnitCode, rangeStart, rangeEnd);

        if (memoryCache.TryGetValue(cacheKey, out DashboardSummaryDto? cachedResult) && cachedResult is not null)
        {
            return cachedResult;
        }

        using var computeTurn = await ComputeLock.AcquireAsync(cacheKey, cancellationToken);

        // Otro cálculo pudo terminar mientras esta petición esperaba su turno.
        if (memoryCache.TryGetValue(cacheKey, out cachedResult) && cachedResult is not null)
        {
            return cachedResult;
        }

        var summary = await ComputeAsync(legacySystemCode, businessUnitCode, rangeStart, rangeEnd, cancellationToken);
        memoryCache.Set(cacheKey, summary, TimeSpan.FromMinutes(CacheDurationMinutes));
        return summary;
    }

    public async Task<DashboardSummaryDto> RefreshSummaryAsync(string? legacySystemCode, string? businessUnitCode,
        DateOnly? dateFrom, DateOnly? dateTo, CancellationToken cancellationToken = default)
    {
        var (rangeStart, rangeEnd) = ResolveRange(dateFrom, dateTo);
        var cacheKey = CacheKey(legacySystemCode, businessUnitCode, rangeStart, rangeEnd);

        using var computeTurn = await ComputeLock.AcquireAsync(cacheKey, cancellationToken);

        // Si mientras esperaba el turno alguien ya lo calculó, no se repite.
        if (memoryCache.TryGetValue(cacheKey, out DashboardSummaryDto? current)
            && current is not null
            && current.LastErpSync is { } computedAt
            && DateTime.UtcNow - computedAt < MinRefreshAge)
        {
            return current;
        }

        // El valor anterior sigue sirviéndose desde la caché hasta que el nuevo esté listo.
        var summary = await ComputeAsync(legacySystemCode, businessUnitCode, rangeStart, rangeEnd, cancellationToken);
        memoryCache.Set(cacheKey, summary, TimeSpan.FromMinutes(CacheDurationMinutes));
        return summary;
    }

    /// <summary>Rango por defecto: los últimos 7 días hasta hoy (fecha local del servidor).</summary>
    private static (DateOnly From, DateOnly To) ResolveRange(DateOnly? dateFrom, DateOnly? dateTo)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        return (dateFrom ?? today.AddDays(-DefaultRangeDays), dateTo ?? today);
    }

    private static string CacheKey(string? legacySystemCode, string? businessUnitCode, DateOnly rangeStart, DateOnly rangeEnd) =>
        $"dashboard:{legacySystemCode}:{businessUnitCode}:{rangeStart:yyyyMMdd}:{rangeEnd:yyyyMMdd}";

    private async Task<DashboardSummaryDto> ComputeAsync(string? legacySystemCode, string? businessUnitCode,
        DateOnly rangeStart, DateOnly rangeEnd, CancellationToken cancellationToken)
    {
        // 1) Lista de unidades a consultar, en secuencia (usa el contexto de la petición).
        var legacySystems = await legacySystemRepository.GetAllAsync(cancellationToken);
        var searches = new List<InvoiceSearchCriteria>();

        foreach (var legacy in legacySystems.Where(l => legacySystemCode is null || l.Code == legacySystemCode))
        {
            var businessUnits = await businessUnitRepository.GetByLegacySystemAsync(legacy.Code, cancellationToken);

            foreach (var businessUnit in businessUnits.Where(b => businessUnitCode is null || b.Code == businessUnitCode))
            {
                searches.Add(new InvoiceSearchCriteria
                {
                    LegacySystemCode = legacy.Code,
                    BusinessUnitCode = businessUnit.Code,
                    DateFrom = rangeStart,
                    DateTo = rangeEnd
                });
            }
        }

        // 2) Búsqueda de cada unidad con paralelismo acotado y un alcance propio por unidad.
        using var gate = new SemaphoreSlim(MaxConcurrentBusinessUnits);
        var searchTasks = searches.Select(async criteria =>
        {
            await gate.WaitAsync(cancellationToken);
            try
            {
                using var scope = scopeFactory.CreateScope();
                var invoiceService = scope.ServiceProvider.GetRequiredService<IInvoiceService>();
                return await invoiceService.SearchAllAsync(criteria, cancellationToken);
            }
            finally
            {
                gate.Release();
            }
        }).ToList();

        // Task.WhenAll conserva el orden de las unidades, así el resultado es el mismo que en secuencia.
        var resultsByUnit = await Task.WhenAll(searchTasks);

        var allInvoices = new List<InvoiceSummaryDto>();
        foreach (var unitResult in resultsByUnit)
        {
            allInvoices.AddRange(unitResult);
        }

        // Documentos generados en los sistemas legados. Los que existen SOLO en el ERP
        // (SentToErpPendingLegacy) no se generaron en un legado: se cuentan aparte.
        var legacyInvoices = allInvoices
            .Where(s => s.FinalStatus != InvoiceFinalStatus.SentToErpPendingLegacy)
            .ToList();
        var erpOnlyCount = allInvoices.Count - legacyInvoices.Count;

        var counters = new DashboardCounterDto
        {
            TotalLegacy = legacyInvoices.Count,
            ExtractedToStg = legacyInvoices.Count(s => s.IsExtractedToStg),
            NotExtracted = legacyInvoices.Count(s => s.FinalStatus == InvoiceFinalStatus.NotExtracted),
            Reconciled = legacyInvoices.Count(s => s.FinalStatus == InvoiceFinalStatus.Reconciled),
            Inconsistent = legacyInvoices.Count(s => s.FinalStatus == InvoiceFinalStatus.Inconsistent),
            Error = legacyInvoices.Count(s => s.FinalStatus == InvoiceFinalStatus.Error),
            NotAvailable = legacyInvoices.Count(s => s.FinalStatus == InvoiceFinalStatus.NotAvailable)
        };

        var topErrorCategories = legacyInvoices
            .Where(s => s.HasError && !string.IsNullOrWhiteSpace(s.ErrorMessage))
            .GroupBy(s => Truncate(s.ErrorMessage!))
            .Select(g => new DashboardCategoryCountDto { Category = g.Key, Count = g.Count() })
            .OrderByDescending(c => c.Count)
            .Take(5)
            .ToList();

        var recentErrors = legacyInvoices
            .Where(s => s.HasError)
            .OrderByDescending(s => s.TransactionDate)
            .Take(10)
            .ToList();

        var criticalBu = legacyInvoices
            .Where(s => s.HasError)
            .GroupBy(s => s.BusinessUnitCode)
            .OrderByDescending(g => g.Count())
            .FirstOrDefault()
            ?.Select(s => $"{s.BusinessUnitCode} - {s.BusinessUnitName}")
            .FirstOrDefault() ?? "N/A";

        var conciliationRate = counters.TotalLegacy > 0
            ? (decimal)counters.Reconciled / counters.TotalLegacy * 100
            : 0;

        return new DashboardSummaryDto
        {
            Counters = counters,
            TopErrorCategories = topErrorCategories,
            RecentErrors = recentErrors,
            ConciliationRate = conciliationRate,
            CriticalBusinessUnit = criticalBu,
            LastErpSync = DateTime.UtcNow,
            DateFrom = rangeStart,
            DateTo = rangeEnd,
            GeneratedInLegacy = legacyInvoices.Count,
            SentToErp = legacyInvoices.Count(s => s.ExistsInErp),
            ExistsOnlyInErp = erpOnlyCount,
            ProcessedThisWeek = legacyInvoices.Count,
            PendingReprocessing = 0
        };
    }

    private static string Truncate(string text) => text.Length <= 60 ? text : text[..60] + "...";
}
