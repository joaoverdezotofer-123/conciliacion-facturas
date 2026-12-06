using ClosedXML.Excel;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Application.Models;
using tesis.Backend.Application.Services;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.Enums;
using tesis.Backend.Domain.Rules;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Infrastructure.Export;

/// <inheritdoc cref="IInvoiceExportService"/>
/// <remarks>
/// Exporta SIEMPRE el resultado completo del filtro aplicado (no solo la página actual),
/// tal como exige el módulo de conciliación de facturas.
/// </remarks>
public sealed class InvoiceExportService(
    ILegacyInvoiceRepository legacyInvoiceRepository,
    IStgInvoiceRepository stgInvoiceRepository,
    IErpInvoiceErrorRepository erpInvoiceErrorRepository,
    IInvoiceMatchingService invoiceMatchingService,
    IErrorDiagnosticService errorDiagnosticService,
    IDiagnosticRuleRepository diagnosticRuleRepository,
    IErrorCategoryAreaRepository errorCategoryAreaRepository,
    IIntelligentErrorClassifier intelligentErrorClassifier,
    IErrorAreaDerivationRepository errorAreaDerivationRepository) : IInvoiceExportService
{
    private static readonly string[] ColumnHeaders =
    [
        "Sistema origen", "Código unidad negocio", "Unidad negocio", "Organización ERP", "Documento", "Tipo documento",
        "Identificación", "Cliente", "Fecha legado", "Fecha contable legado", "Monto legado",
        "Extraída STG", "Id STG", "Estado STG", "Fecha carga STG", "Fecha proceso STG",
        "Existe ERP", "TRX Number ERP", "Fecha ERP", "Fecha contable ERP", "Monto ERP",
        "Estado conciliación", "Estado final", "Error BI", "Estado error BI", "Fecha error BI",
        "Categoría diagnóstico", "Posible causa", "Acción recomendada", "Área atención sugerida", "Responsable sugerido", "Reprocesable",
        "Área derivada (decisión)", "Estado derivación"
    ];

    public async Task<byte[]> ExportAsync(InvoiceSearchCriteria criteria, CancellationToken cancellationToken = default)
    {
        // Resuelve la organización ERP ANTES de lanzar tasks paralelas (evita concurrencia en DbContext).
        var erpOrganizationName = await invoiceMatchingService.ResolveErpOrganizationAsync(
            criteria.LegacySystemCode, criteria.BusinessUnitCode, cancellationToken);

        // Legado (lento), STG (rápido), ERP (reporte BI) y ERRORS (reporte BI) en
        // paralelo -- ver comentario equivalente en InvoiceService.SearchAllAsync.
        var legacyTask = legacyInvoiceRepository.SearchAsync(criteria, cancellationToken);
        var stgTask = stgInvoiceRepository.SearchAsync(
            criteria.DateFrom, criteria.DateTo, criteria.LegacySystemCode, criteria.BusinessUnitCode, cancellationToken);
        var erpTask = invoiceMatchingService.PrefetchErpInvoicesAsync(
            erpOrganizationName, criteria.DateFrom, criteria.DateTo, cancellationToken);
        var errorsTask = erpInvoiceErrorRepository.SearchByDateRangeAsync(
            criteria.DateFrom, criteria.DateTo, criteria.BusinessUnitCode, cancellationToken);
        await Task.WhenAll(legacyTask, stgTask, erpTask, errorsTask);

        var legacyInvoices = legacyTask.Result;
        var stgInvoices = stgTask.Result;
        var erpByDocNumber = erpTask.Result;
        var errors = errorsTask.Result;

        var stgByKey = new Dictionary<string, StgInvoice>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in stgInvoices)
        {
            var lookupKey = StgLookupKey(c.LegacyCode, c.BusinessUnitCode, c.TransactionType, c.DocumentNumber);
            if (!stgByKey.TryGetValue(lookupKey, out var existing) || c.TransactionDate >= existing.TransactionDate)
            {
                stgByKey[lookupKey] = c;
            }
        }

        // Arma diccionario de errores por clave (legado + documento, SIN unidad de negocio)
        var errorsByKey = new Dictionary<string, ErpInvoiceError>(StringComparer.OrdinalIgnoreCase);
        foreach (var error in errors)
        {
            var key = ErrorLookupKey(error.LegacyCode, error.BusinessUnitCode, error.DocumentNumber);
            if (!errorsByKey.TryGetValue(key, out var existing) || error.LastUpdateDate >= existing.LastUpdateDate)
            {
                errorsByKey[key] = error;
            }
        }

        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Conciliación de Facturas");

        for (var col = 0; col < ColumnHeaders.Length; col++)
        {
            worksheet.Cell(1, col + 1).Value = ColumnHeaders[col];
        }

        // Las filas se arman en memoria y se insertan juntas al final (mucho más rápido que celda por celda).
        var rows = new List<object?[]>(legacyInvoices.Count);

        // Precargar reglas diagnósticas y diccionario de áreas de atención para evitar N+1
        var activeRules = await diagnosticRuleRepository.GetActiveAsync(cancellationToken);
        var areaLookup = await errorCategoryAreaRepository.GetLookupDictionaryAsync(cancellationToken);

        // Una sola consulta por lote con las decisiones vigentes de los documentos con error.
        var errorDocNumbers = legacyInvoices
            .Where(l => errorsByKey.ContainsKey(ErrorLookupKey(l.LegacyCode, l.BusinessUnitCode, l.DocumentNumber)))
            .Select(l => l.DocumentNumber)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        IReadOnlyDictionary<string, ErrorAreaDerivation> derivations = errorDocNumbers.Count == 0
            ? new Dictionary<string, ErrorAreaDerivation>()
            : await errorAreaDerivationRepository.GetLatestForDocumentsAsync(
                criteria.LegacySystemCode, criteria.BusinessUnitCode, errorDocNumbers, cancellationToken);

        // Precargar expectedDocumentTypes (mapeo por (legacyCode, transactionType)) para evitar N+1
        var expectedDocTypesByKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var uniqueDocTypes = legacyInvoices
            .Select(l => (l.LegacyCode, l.TransactionType))
            .Distinct()
            .ToList();
        
        foreach (var (legacyCode, transactionType) in uniqueDocTypes)
        {
            var key = $"{legacyCode}|{transactionType}";
            if (!expectedDocTypesByKey.ContainsKey(key))
            {
                var type = await invoiceMatchingService.ResolveExpectedErpDocumentTypeAsync(legacyCode, transactionType, cancellationToken);
                expectedDocTypesByKey[key] = type;
            }
        }

        // Predicciones del modelo para los errores que las reglas no cubren. Se calculan en paralelo (acotado a los
        // núcleos disponibles; el clasificador usa un pool de motores de predicción seguro entre hilos) y el bucle
        // principal solo las consulta. Mismo criterio que la bandeja: reglas primero, ML como respaldo.
        var predictionsByIndex = new System.Collections.Concurrent.ConcurrentDictionary<int, IntelligentErrorPrediction>();
        var pendingPredictions = new List<(int Index, LegacyInvoice Legacy, ErpInvoiceError Error)>();
        for (var i = 0; i < legacyInvoices.Count; i++)
        {
            var candidate = legacyInvoices[i];
            if (!errorsByKey.TryGetValue(ErrorLookupKey(candidate.LegacyCode, candidate.BusinessUnitCode, candidate.DocumentNumber), out var candidateError)
                || string.IsNullOrWhiteSpace(candidateError.OriginalErrorMessage))
            {
                continue;
            }

            if (!errorDiagnosticService.DiagnoseFromErrorText(candidateError.OriginalErrorMessage, activeRules).HasMatch)
            {
                pendingPredictions.Add((i, candidate, candidateError));
            }
        }

        await Parallel.ForEachAsync(
            pendingPredictions,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount, 1, 8),
                CancellationToken = cancellationToken
            },
            async (item, token) =>
            {
                predictionsByIndex[item.Index] = await intelligentErrorClassifier.PredictAsync(new IntelligentErrorInput
                {
                    OriginalErrorMessage = item.Error.OriginalErrorMessage,
                    LegacySystemCode = item.Legacy.LegacyCode,
                    BusinessUnitCode = item.Legacy.BusinessUnitCode,
                    TransactionType = item.Error.TransactionType,
                    IntegrationOrigin = item.Error.LegacyCode,
                    StgStatusRaw = item.Error.Status
                }, token);
            });

        for (var index = 0; index < legacyInvoices.Count; index++)
        {
            var legacy = legacyInvoices[index];
            var key = new InvoiceKey(legacy.LegacyCode, legacy.BusinessUnitCode, legacy.DocumentNumber, legacy.TransactionType);
            stgByKey.TryGetValue(StgLookupKey(legacy.LegacyCode, legacy.BusinessUnitCode, legacy.TransactionType, legacy.DocumentNumber), out var stg);
            erpByDocNumber.TryGetValue(legacy.DocumentNumber, out var erp);
            errorsByKey.TryGetValue(ErrorLookupKey(legacy.LegacyCode, legacy.BusinessUnitCode, legacy.DocumentNumber), out var error);

            // Diagnóstico en memoria (sin queries N+1) usando las reglas pre-cargadas
            var diagnostic = !string.IsNullOrWhiteSpace(error?.OriginalErrorMessage)
                ? errorDiagnosticService.DiagnoseFromErrorText(error.OriginalErrorMessage, activeRules)
                : null;

            string categoryText = diagnostic?.HasMatch == true ? diagnostic.Category : (diagnostic is not null ? "UNKNOWN" : string.Empty);
            string probableCauseText = diagnostic?.ProbableCause ?? string.Empty;
            string recommendedActionText = diagnostic?.RecommendedAction ?? string.Empty;

            // Mismo criterio que la bandeja: si las reglas no cubren el error, usa la predicción ML.
            if (diagnostic is { HasMatch: false } && error is not null && predictionsByIndex.TryGetValue(index, out var prediction))
            {
                if (prediction.IsAvailable && prediction.PredictedCategory is not null)
                {
                    categoryText = prediction.PredictedCategory;
                    probableCauseText = $"Clasificación automática (modelo {prediction.ModelVersion}, confianza {prediction.Confidence:P0})";
                    recommendedActionText = string.Empty;
                }
            }

            string suggestedAreaText = string.Empty;
            string responsibleRoleText = string.Empty;

            if (!string.IsNullOrWhiteSpace(categoryText) && areaLookup.TryGetValue(categoryText, out var area))
            {
                suggestedAreaText = area.AreaName;
                responsibleRoleText = area.ResponsibleRole ?? string.Empty;
            }

            // IMPORTANTE: se evalúa la elegibilidad de reproceso directamente (reutilizando el
            // `stg`/`erp`/`error` ya obtenidos arriba), en vez de llamar a
            // IReprocessingService.ValidateAsync(key), que volvía a consultar el legado real
            // completo (OPENQUERY) y STG por cada factura — para 729 facturas eso eran cientos de
            // llamadas remotas adicionales y era la causa directa del timeout al exportar.
            var validation = ReprocessingEligibilityEvaluator.Evaluate(
                existsInStg: stg is not null, existsInErp: erp is not null, error: error, activeRules: activeRules);

            var baseStatus = InvoiceStatusCalculator.Calculate(existsInStg: stg is not null, existsInErp: erp is not null, hasErpError: error is not null);
            InvoiceFinalStatus finalStatus;
            bool? isReconciled = null;

            if (baseStatus is null && erp is not null)
            {
                var expectedDocTypeKey = $"{legacy.LegacyCode}|{legacy.TransactionType}";
                var expectedErpDocumentType = expectedDocTypesByKey[expectedDocTypeKey];
                var (reconciled, _) = InvoiceReconciliationComparer.Compare(legacy, erp, erpOrganizationName, expectedErpDocumentType);
                isReconciled = reconciled;
                finalStatus = reconciled ? InvoiceFinalStatus.Reconciled : InvoiceFinalStatus.Inconsistent;
            }
            else
            {
                finalStatus = baseStatus ?? InvoiceFinalStatus.NotAvailable;
            }

            if (criteria.Status is not null && finalStatus != criteria.Status)
            {
                continue;
            }

            derivations.TryGetValue(legacy.DocumentNumber, out var derivation);

            // El orden de las columnas debe coincidir con ColumnHeaders.
            rows.Add(
            [
                legacy.LegacyCode,
                legacy.BusinessUnitCode,
                legacy.BusinessUnitName,
                erpOrganizationName ?? string.Empty,
                legacy.DocumentNumber,
                legacy.TransactionType,
                legacy.CustomerIdentification,
                legacy.CustomerName,
                legacy.TransactionDate.ToString("yyyy-MM-dd"),
                legacy.AccountingDate.ToString("yyyy-MM-dd"),
                legacy.TotalAmount,

                stg is not null ? "Extraída" : "No extraída",
                stg?.Id ?? string.Empty,
                stg?.StgStatusRaw ?? string.Empty,
                stg?.LoadDate.ToString("yyyy-MM-dd") ?? string.Empty,
                stg?.ProcessDate?.ToString("yyyy-MM-dd") ?? string.Empty,

                erp is not null ? "Sí" : "No",
                erp?.ErpTransactionNumber ?? string.Empty,
                erp?.TransactionDate.ToString("yyyy-MM-dd") ?? string.Empty,
                erp?.AccountingDate.ToString("yyyy-MM-dd") ?? string.Empty,
                erp is not null ? erp.Total : null,

                isReconciled switch { true => "Conciliada", false => "Inconsistente", null => "N/A" },
                FinalStatusLabel(finalStatus),
                error?.OriginalErrorMessage ?? "N/D",
                error?.Status ?? string.Empty,
                error?.LastUpdateDate.ToString("yyyy-MM-dd HH:mm") ?? string.Empty,

                // Categoría diagnóstico, causa, acción recomendada, área y responsable sugerido
                categoryText,
                probableCauseText,
                recommendedActionText,
                suggestedAreaText,
                responsibleRoleText,
                validation.CanReprocess ? "Sí" : "No",

                derivation?.FinalAreaName ?? string.Empty,
                derivation is null
                    ? (error is null ? string.Empty : "Pendiente")
                    : (derivation.WasAccepted ? "Confirmada" : "Reasignada")
            ]);
        }

        if (rows.Count > 0)
        {
            worksheet.Cell(2, 1).InsertData(rows);
        }

        // "Error BI" (columna 24) con ajuste de texto: se aplica a la columna completa, no celda por celda.
        worksheet.Column(24).Style.Alignment.WrapText = true;

        var lastRow = Math.Max(rows.Count + 1, 1);
        var dataRange = worksheet.Range(1, 1, lastRow, ColumnHeaders.Length);
        dataRange.SetAutoFilter();
        worksheet.SheetView.FreezeRows(1);
        worksheet.Columns().AdjustToContents(1, 60);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static string StgLookupKey(string legacyCode, string businessUnitCode, string transactionType, string documentNumber) =>
        $"{legacyCode}|{businessUnitCode}|{transactionType}|{documentNumber}";

    private static string ErrorLookupKey(string legacyCode, string businessUnitCode, string documentNumber) =>
        $"{legacyCode}|{businessUnitCode}|{documentNumber}";

    private static string FinalStatusLabel(InvoiceFinalStatus status) => status switch
    {
        InvoiceFinalStatus.Reconciled => "Conciliada",
        InvoiceFinalStatus.Inconsistent => "Inconsistente",
        InvoiceFinalStatus.Error => "Error",
        InvoiceFinalStatus.NotAvailable => "N/D",
        InvoiceFinalStatus.NotExtracted => "No extraída",
        _ => status.ToString()
    };
}
