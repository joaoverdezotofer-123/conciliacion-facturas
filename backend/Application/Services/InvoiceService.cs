using System.Diagnostics;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Application.Models;
using tesis.Backend.Common.Concurrency;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.Enums;
using tesis.Backend.Domain.Rules;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Application.Services;

/// <inheritdoc cref="IInvoiceService"/>
public sealed class InvoiceService(
    ILegacyInvoiceRepository legacyInvoiceRepository,
    IStgInvoiceRepository stgInvoiceRepository,
    IErpInvoiceErrorRepository erpInvoiceErrorRepository,
    IDiagnosticRuleRepository diagnosticRuleRepository,
    IInvoiceMatchingService invoiceMatchingService,
    IMemoryCache memoryCache,
    ILogger<InvoiceService> logger) : IInvoiceService
{
    /// <summary>
    /// Duración del resultado ya cruzado de una búsqueda. Igual que las cachés de los repositorios remotos
    /// (5 min): sirve para que paginar, abrir la bandeja, el dashboard o exportar el mismo rango no repita
    /// el cruce de miles de documentos ni las consultas remotas.
    /// </summary>
    private static readonly TimeSpan SearchCacheDuration = TimeSpan.FromMinutes(5);

    /// <summary>Evita que dos peticiones idénticas y simultáneas calculen la misma búsqueda dos veces.</summary>
    private static readonly KeyedAsyncLock SearchLock = new();

    public async Task<PagedResultDto<InvoiceSummaryDto>> SearchAsync(InvoiceSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        var all = await SearchAllAsync(criteria, cancellationToken);

        var page = Math.Max(criteria.Page, 1);
        var pageSize = criteria.PageSize is > 0 and <= 500 ? criteria.PageSize : 25;

        var items = all.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return new PagedResultDto<InvoiceSummaryDto>
        {
            Items = items,
            TotalCount = all.Count,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<IReadOnlyList<InvoiceSummaryDto>> SearchAllAsync(InvoiceSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        // La caché guarda el resultado SIN filtrar por estado; el filtro se aplica después, así una sola
        // búsqueda sirve a todos los estados.
        var all = await GetOrBuildAllAsync(criteria, cancellationToken);

        return criteria.Status is null
            ? all
            : all.Where(summary => summary.FinalStatus == criteria.Status).ToList();
    }

    private async Task<IReadOnlyList<InvoiceSummaryDto>> GetOrBuildAllAsync(InvoiceSearchCriteria criteria, CancellationToken cancellationToken)
    {
        var cacheKey = "invoice-search:" +
            $"{criteria.LegacySystemCode?.Trim().ToUpperInvariant()}:{criteria.BusinessUnitCode?.Trim().ToUpperInvariant()}:" +
            $"{criteria.DateFrom:yyyyMMdd}:{criteria.DateTo:yyyyMMdd}";

        if (memoryCache.TryGetValue(cacheKey, out IReadOnlyList<InvoiceSummaryDto>? cached) && cached is not null)
        {
            return cached;
        }

        using var searchTurn = await SearchLock.AcquireAsync(cacheKey, cancellationToken);

        // Otra petición idéntica pudo terminar mientras esta esperaba su turno.
        if (memoryCache.TryGetValue(cacheKey, out cached) && cached is not null)
        {
            return cached;
        }

        var built = (await BuildAllAsync(criteria, cancellationToken)).AsReadOnly();
        memoryCache.Set(cacheKey, built, SearchCacheDuration);
        return built;
    }

    private async Task<List<InvoiceSummaryDto>> BuildAllAsync(InvoiceSearchCriteria criteria, CancellationToken cancellationToken)
    {
        // Resuelve la organización ERP ANTES de lanzar tasks paralelas (evita concurrencia en DbContext).
        var erpOrganizationName = await invoiceMatchingService.ResolveErpOrganizationAsync(
            criteria.LegacySystemCode, criteria.BusinessUnitCode, cancellationToken);

        // Legado (lento, OPENQUERY/base remota), STG (rápido, tabla física local), ERP (reporte BI) y
        // ERRORS (reporte BI) se consultan en PARALELO -- son independientes entre sí --
        // en vez de secuencial, para no sumar sus tiempos de respuesta.
        // Cada fuente registra cuánto tardó: la búsqueda total dura lo que la más lenta, y el log permite
        // saber cuál es sin adivinar.
        var total = Stopwatch.StartNew();
        var legacyTask = TimedAsync("legado", criteria, legacyInvoiceRepository.SearchAsync(criteria, cancellationToken));
        var stgTask = TimedAsync("STG", criteria, BuildStgLookupAsync(criteria, cancellationToken));
        var erpTask = TimedAsync("ERP documentos", criteria, invoiceMatchingService.PrefetchErpInvoicesAsync(
            erpOrganizationName, criteria.DateFrom, criteria.DateTo, cancellationToken));
        var errorsTask = TimedAsync("ERP errores", criteria, erpInvoiceErrorRepository.SearchByDateRangeAsync(
            criteria.DateFrom, criteria.DateTo, criteria.BusinessUnitCode, cancellationToken));
        await Task.WhenAll(legacyTask, stgTask, erpTask, errorsTask);
        var fetchMs = total.ElapsedMilliseconds;

        var legacyInvoices = legacyTask.Result;
        var stgByKey = stgTask.Result;
        var erpByDocNumber = erpTask.Result;
        var errors = errorsTask.Result;

        // Arma diccionario de errores por clave (legado + BU + documento)
        // para lookup O(1) en BuildSummaryAsync en vez de N+1 queries
        var errorsByKey = new Dictionary<string, ErpInvoiceError>(StringComparer.OrdinalIgnoreCase);
        foreach (var error in errors)
        {
            var key = ErrorLookupKey(error.LegacyCode, error.BusinessUnitCode, error.DocumentNumber);
            // Si hay múltiples errores para el mismo documento, se conserva el más reciente
            if (!errorsByKey.TryGetValue(key, out var existing) || error.LastUpdateDate >= existing.LastUpdateDate)
            {
                errorsByKey[key] = error;
            }
        }

        // Datos auxiliares resueltos UNA vez para todo el lote. Antes, por cada factura se consultaba la base
        // local para la organización ERP, el mapeo del tipo de documento y las reglas de diagnóstico
        // (decenas de miles de consultas en un mes). La organización de la unidad ya se resolvió arriba.
        var batch = new BatchLookups(
            activeRules: errorsByKey.Count > 0
                ? await diagnosticRuleRepository.GetActiveAsync(cancellationToken)
                : Array.Empty<DiagnosticRule>());
        batch.Organizations[UnitKey(criteria.LegacySystemCode, criteria.BusinessUnitCode)] = erpOrganizationName;

        var results = new List<InvoiceSummaryDto>(legacyInvoices.Count + erpByDocNumber.Count);

        // Procesa primero los documentos de Legacy (búsqueda principal, sin cambios).
        foreach (var legacy in legacyInvoices)
        {
            results.Add(await BuildSummaryAsync(legacy, stgByKey, erpByDocNumber, errorsByKey, batch, cancellationToken));
        }

        // Agrega documentos que existen SOLO en ERP (no en Legacy).
        // Esto permite ver facturas enviadas a ERP pero aún no procesadas en Legacy.
        var legacyDocNumbers = new HashSet<string>(legacyInvoices.Select(l => l.DocumentNumber), StringComparer.OrdinalIgnoreCase);
        foreach (var erp in erpByDocNumber.Values)
        {
            // Si ya fue procesado como parte de Legacy, saltarlo.
            if (legacyDocNumbers.Contains(erp.DocumentNumber))
            {
                continue;
            }

            results.Add(BuildSummaryFromErpOnly(erp, erpOrganizationName ?? "Unknown", criteria.LegacySystemCode, criteria.BusinessUnitCode));
        }

        logger.LogInformation(
            "Búsqueda {Legacy}/{Unit} {From} a {To}: {Count} documentos; fuentes en paralelo {FetchMs} ms, cruce {CrossMs} ms.",
            criteria.LegacySystemCode, criteria.BusinessUnitCode, criteria.DateFrom, criteria.DateTo,
            results.Count, fetchMs, total.ElapsedMilliseconds - fetchMs);

        return results;
    }

    /// <summary>Espera una consulta remota y registra cuánto tardó, sin alterar su resultado ni sus excepciones.</summary>
    private async Task<T> TimedAsync<T>(string source, InvoiceSearchCriteria criteria, Task<T> task)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            return await task;
        }
        finally
        {
            logger.LogInformation("Búsqueda {Unit} {From} a {To}: {Source} respondió en {Ms} ms.",
                criteria.BusinessUnitCode, criteria.DateFrom, criteria.DateTo, source, sw.ElapsedMilliseconds);
        }
    }

    public async Task<InvoiceSummaryDto?> GetAsync(InvoiceKey key, CancellationToken cancellationToken = default)
    {
        var legacy = await legacyInvoiceRepository.GetAsync(key, cancellationToken);
        return legacy is null ? null : await BuildSummaryAsync(legacy, stgByKey: null, erpByDocNumber: null, errorsByKey: null, batch: null, cancellationToken);
    }

    /// <summary>
    /// Trae en una sola llamada remota TODAS las facturas de STG del rango/legado/unidad de negocio
    /// de <paramref name="criteria"/>, y arma un diccionario por clave de cruce real
    /// (Legado + UnidadNegocio + TipoTransaccion + Documento, ignorando mayúsculas/minúsculas).
    /// </summary>
    private async Task<Dictionary<string, StgInvoice>> BuildStgLookupAsync(InvoiceSearchCriteria criteria, CancellationToken cancellationToken)
    {
        var stgInvoices = await stgInvoiceRepository.SearchAsync(
            criteria.DateFrom, criteria.DateTo, criteria.LegacySystemCode, criteria.BusinessUnitCode, cancellationToken);

        var lookup = new Dictionary<string, StgInvoice>(StringComparer.OrdinalIgnoreCase);
        foreach (var stg in stgInvoices)
        {
            // Si hay más de una fila para la misma clave (no debería, pero por seguridad), se
            // conserva la más reciente por fecha de transacción (mismo criterio que GetAsync).
            var lookupKey = StgLookupKey(stg.LegacyCode, stg.BusinessUnitCode, stg.TransactionType, stg.DocumentNumber);
            if (!lookup.TryGetValue(lookupKey, out var existing) || stg.TransactionDate >= existing.TransactionDate)
            {
                lookup[lookupKey] = stg;
            }
        }

        return lookup;
    }

    private static string StgLookupKey(string legacyCode, string businessUnitCode, string transactionType, string documentNumber) =>
        $"{legacyCode}|{businessUnitCode}|{transactionType}|{documentNumber}";

    private static string ErrorLookupKey(string legacyCode, string businessUnitCode, string documentNumber) =>
        $"{legacyCode}|{businessUnitCode}|{documentNumber}";

    /// <summary>
    /// Construye un resumen de factura a partir de un documento que existe SOLO en ERP
    /// (no ha sido extraído a Legacy aún). Útil para mostrar facturas en tránsito entre
    /// sistemas o en proceso de integración.
    /// </summary>
    private static InvoiceSummaryDto BuildSummaryFromErpOnly(
        ErpInvoice erp, string erpOrganizationName, string legacySystemCode, string businessUnitCode)
    {
        return new InvoiceSummaryDto
        {
            LegacySystemCode = legacySystemCode,
            BusinessUnitCode = businessUnitCode,
            BusinessUnitName = erpOrganizationName,
            DocumentNumber = erp.DocumentNumber,
            TransactionType = erp.DocumentType,
            CustomerIdentification = string.Empty,
            CustomerName = erp.CustomerName,
            TransactionDate = erp.TransactionDate,
            LegacyAmount = 0m,

            IsExtractedToStg = false,
            StgStatusRaw = null,

            ExistsInErp = true,
            ErpTransactionNumber = erp.ErpTransactionNumber,
            ErpAmount = erp.Total,

            FinalStatus = InvoiceFinalStatus.SentToErpPendingLegacy,
            HasError = false,
            ErrorMessage = null,
            CanReprocess = false
        };
    }

    private async Task<InvoiceSummaryDto> BuildSummaryAsync(
        LegacyInvoice legacy, Dictionary<string, StgInvoice>? stgByKey, IReadOnlyDictionary<string, ErpInvoice>? erpByDocNumber, Dictionary<string, ErpInvoiceError>? errorsByKey, BatchLookups? batch, CancellationToken cancellationToken)
    {
        var key = new InvoiceKey(legacy.LegacyCode, legacy.BusinessUnitCode, legacy.DocumentNumber, legacy.TransactionType);

        // Si se pasó el diccionario prefetch (búsqueda en lote), se usa lookup local en memoria;
        // si no (consulta puntual de un único documento), se hace la llamada remota individual.
        StgInvoice? stg;
        if (stgByKey is not null)
        {
            stgByKey.TryGetValue(StgLookupKey(legacy.LegacyCode, legacy.BusinessUnitCode, legacy.TransactionType, legacy.DocumentNumber), out stg);
        }
        else
        {
            stg = await stgInvoiceRepository.GetAsync(key, legacy.TransactionDate, cancellationToken);
        }

        // Igual que arriba, pero para ERP: en búsqueda en lote se usa el diccionario prefetch por
        // número de documento (evita invocar el reporte BI una vez por factura); en consulta
        // puntual se llama al matching service (que sí hace la llamada remota individual).
        ErpInvoice? erp;
        if (erpByDocNumber is not null)
        {
            erpByDocNumber.TryGetValue(legacy.DocumentNumber, out erp);
        }
        else
        {
            erp = await invoiceMatchingService.FindErpInvoiceAsync(key, cancellationToken);
        }

        // Igual que STG y ERP: en búsqueda en lote se usa el diccionario prefetch de errores;
        // en consulta puntual se llama al repositorio individual (GetLatestAsync).
        ErpInvoiceError? error;
        if (errorsByKey is not null)
        {
            errorsByKey.TryGetValue(ErrorLookupKey(legacy.LegacyCode, legacy.BusinessUnitCode, legacy.DocumentNumber), out error);
        }
        else
        {
            error = await erpInvoiceErrorRepository.GetLatestAsync(key, cancellationToken);
        }

        var baseStatus = InvoiceStatusCalculator.Calculate(existsInStg: stg is not null, existsInErp: erp is not null, hasErpError: error is not null);

        InvoiceFinalStatus finalStatus;
        if (baseStatus is null)
        {
            // Existe en ERP: el estado definitivo (Reconciled/Inconsistent) se resuelve comparando campos.
            var erpOrganizationName = await ResolveOrganizationAsync(batch, legacy.LegacyCode, legacy.BusinessUnitCode, cancellationToken);
            var expectedErpDocumentType = await ResolveExpectedDocumentTypeAsync(batch, legacy.LegacyCode, legacy.TransactionType, cancellationToken);
            var (isReconciled, _) = Domain.Rules.InvoiceReconciliationComparer.Compare(legacy, erp!, erpOrganizationName, expectedErpDocumentType);
            finalStatus = isReconciled ? InvoiceFinalStatus.Reconciled : InvoiceFinalStatus.Inconsistent;
        }
        else
        {
            finalStatus = baseStatus.Value;
        }

        var canReprocess = batch is not null
            ? ReprocessingEligibilityEvaluator.Evaluate(
                existsInStg: stg is not null, existsInErp: erp is not null, error: error, activeRules: batch.ActiveRules).CanReprocess
            : (await ReprocessingEligibilityEvaluator.EvaluateAsync(
                existsInStg: stg is not null, existsInErp: erp is not null, error: error,
                diagnosticRuleRepository: diagnosticRuleRepository, cancellationToken: cancellationToken)).CanReprocess;

        return new InvoiceSummaryDto
        {
            LegacySystemCode = legacy.LegacyCode,
            BusinessUnitCode = legacy.BusinessUnitCode,
            BusinessUnitName = legacy.BusinessUnitName,
            DocumentNumber = legacy.DocumentNumber,
            TransactionType = legacy.TransactionType,
            CustomerIdentification = legacy.CustomerIdentification,
            CustomerName = legacy.CustomerName,
            TransactionDate = legacy.TransactionDate,
            LegacyAmount = legacy.TotalAmount,
            IsExtractedToStg = stg is not null,
            StgStatusRaw = stg?.StgStatusRaw,
            ExistsInErp = erp is not null,
            ErpTransactionNumber = erp?.ErpTransactionNumber,
            ErpAmount = erp?.Total,
            FinalStatus = finalStatus,
            HasError = error is not null,
            ErrorMessage = error?.OriginalErrorMessage,
            CanReprocess = canReprocess
        };
    }

    private static string UnitKey(string legacyCode, string businessUnitCode) => $"{legacyCode}|{businessUnitCode}";

    /// <summary>Organización ERP de la unidad: en lote se consulta una vez por unidad; suelto, siempre a la base.</summary>
    private async Task<string?> ResolveOrganizationAsync(BatchLookups? batch, string legacyCode, string businessUnitCode, CancellationToken cancellationToken)
    {
        if (batch is null)
        {
            return await invoiceMatchingService.ResolveErpOrganizationAsync(legacyCode, businessUnitCode, cancellationToken);
        }

        var key = UnitKey(legacyCode, businessUnitCode);
        if (!batch.Organizations.TryGetValue(key, out var name))
        {
            name = await invoiceMatchingService.ResolveErpOrganizationAsync(legacyCode, businessUnitCode, cancellationToken);
            batch.Organizations[key] = name;
        }

        return name;
    }

    /// <summary>Tipo de documento esperado en el ERP: en lote se consulta una vez por tipo de documento del legado.</summary>
    private async Task<string> ResolveExpectedDocumentTypeAsync(BatchLookups? batch, string legacyCode, string transactionType, CancellationToken cancellationToken)
    {
        if (batch is null)
        {
            return await invoiceMatchingService.ResolveExpectedErpDocumentTypeAsync(legacyCode, transactionType, cancellationToken);
        }

        var key = $"{legacyCode}|{transactionType}";
        if (!batch.ExpectedDocumentTypes.TryGetValue(key, out var expected))
        {
            expected = await invoiceMatchingService.ResolveExpectedErpDocumentTypeAsync(legacyCode, transactionType, cancellationToken);
            batch.ExpectedDocumentTypes[key] = expected;
        }

        return expected;
    }

    /// <summary>Datos de apoyo de una búsqueda en lote, resueltos una sola vez (no se comparten entre peticiones).</summary>
    private sealed class BatchLookups(IReadOnlyList<DiagnosticRule> activeRules)
    {
        public IReadOnlyList<DiagnosticRule> ActiveRules { get; } = activeRules;
        public Dictionary<string, string?> Organizations { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> ExpectedDocumentTypes { get; } = new(StringComparer.OrdinalIgnoreCase);
    }
}
