using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Application.Models;
using tesis.Backend.Domain.ValueObjects;
using tesis.Backend.Infrastructure.Authentication;

namespace tesis.Backend.Api.Controllers;

/// <summary>
/// Búsqueda, detalle, trazabilidad, conciliación, diagnóstico y exportación a Excel de facturas.
/// El universo de análisis siempre parte del sistema legado, delimitado por sistema origen,
/// unidad de negocio y rango de fechas (filtros obligatorios). Accesible a cualquier rol autenticado
/// (Administrador, Usuario, Auditor): es funcionalidad de solo lectura/consulta.
/// </summary>
[ApiController]
[Route("api/invoices")]
[Authorize]
public sealed class InvoicesController(
    IInvoiceService invoiceService,
    IInvoiceTraceabilityService traceabilityService,
    IReconciliationService reconciliationService,
    IErrorDiagnosticService errorDiagnosticService,
    IInvoiceExportService invoiceExportService,
    IAuditService auditService,
    IErpInvoiceErrorRepository errorRepository,
    IIntelligentErrorClassifier intelligentErrorClassifier,
    IErrorCategoryAreaRepository errorCategoryAreaRepository) : ControllerBase
{
    /// <summary>Rango de fechas máximo (en días) permitido por consulta, parametrizable en el futuro.</summary>
    private const int MaxDateRangeDays = 31;

    [HttpGet]
    [ProducesResponseType<PagedResultDto<InvoiceSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResultDto<InvoiceSummaryDto>>> Search([FromQuery] InvoiceSearchFilterDto filter, CancellationToken cancellationToken)
    {
        if (!TryValidateFilter(filter, out var problem))
        {
            return problem;
        }

        var criteria = ToCriteria(filter);
        var result = await invoiceService.SearchAsync(criteria, cancellationToken);

        await auditService.LogAsync(User.GetUserId().ToString(), User.GetUserEmail(), "SearchInvoices", filter.LegacySystemCode, filter.BusinessUnitCode,
            documentNumber: filter.DocumentNumber, result: "Consultado",
            details: $"Rango {filter.DateFrom:yyyy-MM-dd} a {filter.DateTo:yyyy-MM-dd}. {result.TotalCount} factura(s) encontradas.",
            cancellationToken: cancellationToken);

        return Ok(result);
    }

    [HttpGet("export")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Export([FromQuery] InvoiceSearchFilterDto filter, CancellationToken cancellationToken)
    {
        if (!TryValidateFilter(filter, out var problem))
        {
            return problem;
        }

        var criteria = ToCriteria(filter);
        var bytes = await invoiceExportService.ExportAsync(criteria, cancellationToken);

        await auditService.LogAsync(User.GetUserId().ToString(), User.GetUserEmail(), "ExportInvoices", filter.LegacySystemCode, filter.BusinessUnitCode,
            documentNumber: filter.DocumentNumber, result: "Exportado",
            details: $"Rango {filter.DateFrom:yyyy-MM-dd} a {filter.DateTo:yyyy-MM-dd}.", cancellationToken: cancellationToken);

        var fileName = $"Conciliacion_Facturas_{DateTime.UtcNow:yyyyMMdd_HHmm}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    [HttpGet("{legacySystemCode}/{businessUnitCode}/{documentNumber}")]
    [ProducesResponseType<InvoiceSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InvoiceSummaryDto>> Get(string legacySystemCode, string businessUnitCode, string documentNumber,
        [FromQuery] string? transactionType, [FromQuery] DateOnly? transactionDate, CancellationToken cancellationToken)
    {
        var key = new InvoiceKey(legacySystemCode, businessUnitCode, documentNumber, transactionType, transactionDate);
        var invoice = await invoiceService.GetAsync(key, cancellationToken);

        if (invoice is null)
        {
            return NotFoundProblem(key);
        }

        await auditService.LogAsync(User.GetUserId().ToString(), User.GetUserEmail(), "ViewInvoiceDetail", legacySystemCode, businessUnitCode,
            documentNumber, "Consultado", cancellationToken: cancellationToken);

        return Ok(invoice);
    }

    [HttpGet("{legacySystemCode}/{businessUnitCode}/{documentNumber}/trace")]
    [ProducesResponseType<InvoiceTraceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InvoiceTraceDto>> GetTrace(string legacySystemCode, string businessUnitCode, string documentNumber,
        [FromQuery] string? transactionType, [FromQuery] DateOnly? transactionDate, CancellationToken cancellationToken)
    {
        var key = new InvoiceKey(legacySystemCode, businessUnitCode, documentNumber, transactionType, transactionDate);
        var trace = await traceabilityService.GetTraceAsync(key, cancellationToken);

        return trace is null ? NotFoundProblem(key) : Ok(trace);
    }

    [HttpGet("{legacySystemCode}/{businessUnitCode}/{documentNumber}/reconciliation")]
    [ProducesResponseType<ReconciliationResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReconciliationResultDto>> GetReconciliation(string legacySystemCode, string businessUnitCode, string documentNumber,
        [FromQuery] string? transactionType, [FromQuery] DateOnly? transactionDate, CancellationToken cancellationToken)
    {
        var key = new InvoiceKey(legacySystemCode, businessUnitCode, documentNumber, transactionType, transactionDate);
        var reconciliation = await reconciliationService.ReconcileAsync(key, cancellationToken);

        return reconciliation is null ? NotFoundProblem(key) : Ok(reconciliation);
    }

    [HttpGet("{legacySystemCode}/{businessUnitCode}/{documentNumber}/diagnostic")]
    [ProducesResponseType<DiagnosticResultDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DiagnosticResultDto>> GetDiagnostic(string legacySystemCode, string businessUnitCode, string documentNumber,
        [FromQuery] string? transactionType, [FromQuery] DateOnly? transactionDate, CancellationToken cancellationToken)
    {
        var key = new InvoiceKey(legacySystemCode, businessUnitCode, documentNumber, transactionType, transactionDate);
        var diagnostic = await errorDiagnosticService.DiagnoseAsync(key, cancellationToken);

        if (!string.IsNullOrWhiteSpace(diagnostic.Category) && diagnostic.Category != "NO_ERROR")
        {
            var area = await errorCategoryAreaRepository.GetByCategoryCodeAsync(diagnostic.Category, cancellationToken);
            if (area is not null)
            {
                diagnostic.SuggestedArea = new ErrorCategoryAreaDto
                {
                    CategoryCode = area.CategoryCode,
                    AreaName = area.AreaName,
                    Description = area.Description,
                    ResponsibleRole = area.ResponsibleRole,
                    EscalationContact = area.EscalationContact,
                    EstimatedResolutionTime = area.EstimatedResolutionTime
                };
            }
        }

        return Ok(diagnostic);
    }

    /// <summary>
    /// Diagnóstico inteligente de segundo nivel (Machine Learning local supervisado) para clasificar la categoría del error de integración.
    /// Es un componente estrictamente consultivo e informativo que complementa las reglas determinísticas sin alterar el estado de la factura.
    /// </summary>
    [HttpGet("{legacySystemCode}/{businessUnitCode}/{documentNumber}/intelligent-diagnostic")]
    [ProducesResponseType<IntelligentErrorPredictionDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IntelligentErrorPredictionDto>> GetIntelligentDiagnostic(
        string legacySystemCode, string businessUnitCode, string documentNumber,
        [FromQuery] string? transactionType, [FromQuery] DateOnly? transactionDate, CancellationToken cancellationToken)
    {
        var key = new InvoiceKey(legacySystemCode, businessUnitCode, documentNumber, transactionType, transactionDate);
        var error = await errorRepository.GetLatestAsync(key, cancellationToken);

        if (error is null || string.IsNullOrWhiteSpace(error.OriginalErrorMessage))
        {
            return Ok(new IntelligentErrorPredictionDto
            {
                IsAvailable = false,
                Reason = "La factura no posee un error de integración registrado para clasificar."
            });
        }

        var input = new IntelligentErrorInput
        {
            OriginalErrorMessage = error.OriginalErrorMessage,
            LegacySystemCode = legacySystemCode,
            BusinessUnitCode = businessUnitCode,
            TransactionType = error.TransactionType ?? transactionType,
            IntegrationOrigin = error.LegacyCode,
            StgStatusRaw = error.Status
        };

        var prediction = await intelligentErrorClassifier.PredictAsync(input, cancellationToken);

        ErrorCategoryAreaDto? suggestedAreaDto = null;
        if (!string.IsNullOrWhiteSpace(prediction.PredictedCategory))
        {
            var area = await errorCategoryAreaRepository.GetByCategoryCodeAsync(prediction.PredictedCategory, cancellationToken);
            if (area is not null)
            {
                suggestedAreaDto = new ErrorCategoryAreaDto
                {
                    CategoryCode = area.CategoryCode,
                    AreaName = area.AreaName,
                    Description = area.Description,
                    ResponsibleRole = area.ResponsibleRole,
                    EscalationContact = area.EscalationContact,
                    EstimatedResolutionTime = area.EstimatedResolutionTime
                };
            }
        }

        var dto = new IntelligentErrorPredictionDto
        {
            IsAvailable = prediction.IsAvailable,
            PredictedCategory = prediction.PredictedCategory,
            Confidence = prediction.Confidence,
            NeedsManualReview = prediction.NeedsManualReview,
            ModelVersion = prediction.ModelVersion,
            Warning = prediction.Warning,
            Reason = prediction.Reason,
            SuggestedArea = suggestedAreaDto,
            TopPredictions = prediction.TopPredictions.Select(p => new TopCategoryPredictionDto
            {
                Category = p.Category,
                Confidence = p.Confidence
            }).ToList()
        };

        return Ok(dto);
    }

    /// <summary>
    /// Registra la retroalimentación de un analista humano sobre la precisión de la clasificación inteligente en la bitácora de auditoría.
    /// </summary>
    [HttpPost("{legacySystemCode}/{businessUnitCode}/{documentNumber}/intelligent-diagnostic/feedback")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> PostIntelligentFeedback(
        string legacySystemCode, string businessUnitCode, string documentNumber,
        [FromBody] IntelligentDiagnosticFeedbackDto feedback, CancellationToken cancellationToken)
    {
        if (feedback is null)
        {
            return BadRequest("El cuerpo de la solicitud de feedback no puede ser nulo.");
        }

        var details = $"Model: {feedback.ModelVersion}, Predicted: {feedback.PredictedCategory}, Corrected: {feedback.CorrectedCategory ?? "N/A"}, Correct: {feedback.WasCorrect}, Conf: {feedback.Confidence:P1}";

        await auditService.LogAsync(
            User.GetUserId().ToString(),
            User.GetUserEmail(),
            action: "ML_DIAGNOSTIC_FEEDBACK",
            legacySystemCode: legacySystemCode,
            businessUnitCode: businessUnitCode,
            documentNumber: documentNumber,
            result: feedback.WasCorrect ? "Confirmado Correcto" : "Corregido Analista",
            details: details,
            cancellationToken: cancellationToken);

        return Ok(new { success = true, message = "Feedback de clasificación registrado exitosamente en la bitácora." });
    }

    private ActionResult NotFoundProblem(InvoiceKey key) => Problem(
        title: "Factura no encontrada.",
        detail: $"No existe la factura '{key.DocumentNumber}' en el sistema legado '{key.LegacyCode}' para la unidad de negocio '{key.BusinessUnitCode}'.",
        statusCode: StatusCodes.Status404NotFound);

    private bool TryValidateFilter(InvoiceSearchFilterDto filter, out ActionResult problem)
    {
        if (filter.DateTo < filter.DateFrom)
        {
            problem = Problem(title: "Rango de fechas inválido.", detail: "'Fecha hasta' no puede ser anterior a 'Fecha desde'.", statusCode: StatusCodes.Status400BadRequest);
            return false;
        }

        if (filter.DateTo.DayNumber - filter.DateFrom.DayNumber > MaxDateRangeDays)
        {
            problem = Problem(title: "Rango de fechas demasiado amplio.",
                detail: $"El rango de fechas no puede superar los {MaxDateRangeDays} días.", statusCode: StatusCodes.Status400BadRequest);
            return false;
        }

        problem = null!;
        return true;
    }

    [HttpGet("debug/erp-only")]
    public async Task<ActionResult> DebugErpOnly([FromQuery] string erpOrganizationName, [FromQuery] DateOnly dateFrom, [FromQuery] DateOnly dateTo, CancellationToken cancellationToken)
    {
        var matchingService = HttpContext.RequestServices.GetRequiredService<IInvoiceMatchingService>();
        var erpByDocNumber = await matchingService.PrefetchErpInvoicesAsync(erpOrganizationName, dateFrom, dateTo, cancellationToken);
        return Ok(new 
        { 
            Count = erpByDocNumber.Count,
            Invoices = erpByDocNumber.Values.ToList()
        });
    }

    private static InvoiceSearchCriteria ToCriteria(InvoiceSearchFilterDto filter) => new()
    {
        LegacySystemCode = filter.LegacySystemCode,
        BusinessUnitCode = filter.BusinessUnitCode,
        DateFrom = filter.DateFrom,
        DateTo = filter.DateTo,
        DocumentNumber = filter.DocumentNumber,
        CustomerIdentification = filter.CustomerIdentification,
        Status = filter.Status,
        Page = filter.Page,
        PageSize = filter.PageSize
    };
}
