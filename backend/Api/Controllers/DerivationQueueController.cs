using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Application.Models;
using tesis.Backend.Domain.ValueObjects;
using tesis.Backend.Infrastructure.Authentication;

namespace tesis.Backend.Api.Controllers;

/// <summary>
/// Bandeja de derivación: lista en una sola llamada las facturas del legado con error de integración
/// (mismo universo y cruce que la búsqueda de facturas), cada una clasificada por el modelo ML, con
/// su área sugerida y la decisión vigente del usuario. Las decisiones se registran con
/// <see cref="ErrorAreaDerivationController"/>.
/// </summary>
[ApiController]
[Route("api/derivation-queue")]
[Authorize]
public sealed class DerivationQueueController(
    IInvoiceService invoiceService,
    IErpInvoiceErrorRepository errorRepository,
    IIntelligentErrorClassifier intelligentErrorClassifier,
    IErrorCategoryAreaRepository errorCategoryAreaRepository,
    IErrorAreaDerivationRepository derivationRepository,
    IAuditService auditService) : ControllerBase
{
    /// <summary>Mismo límite que la búsqueda de facturas.</summary>
    private const int MaxDateRangeDays = 31;

    [HttpGet]
    [ProducesResponseType<DerivationQueueDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DerivationQueueDto>> Get(
        [FromQuery] string legacySystemCode, [FromQuery] string businessUnitCode,
        [FromQuery] DateOnly dateFrom, [FromQuery] DateOnly dateTo, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(legacySystemCode) || string.IsNullOrWhiteSpace(businessUnitCode))
        {
            return Problem(title: "Filtros incompletos.", detail: "Sistema origen y unidad de negocio son obligatorios.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (dateTo < dateFrom)
        {
            return Problem(title: "Rango de fechas inválido.", detail: "'Fecha hasta' no puede ser anterior a 'Fecha desde'.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (dateTo.DayNumber - dateFrom.DayNumber > MaxDateRangeDays)
        {
            return Problem(title: "Rango de fechas demasiado amplio.",
                detail: $"El rango de fechas no puede superar los {MaxDateRangeDays} días.", statusCode: StatusCodes.Status400BadRequest);
        }

        // Mismo cruce Legado + STG + ERP + errores del ERP que la búsqueda (y su caché).
        var invoices = await invoiceService.SearchAllAsync(new InvoiceSearchCriteria
        {
            LegacySystemCode = legacySystemCode,
            BusinessUnitCode = businessUnitCode,
            DateFrom = dateFrom,
            DateTo = dateTo
        }, cancellationToken);

        var withError = invoices
            .Where(i => i.HasError && !string.IsNullOrWhiteSpace(i.ErrorMessage))
            .OrderBy(i => i.TransactionDate)
            .ThenBy(i => i.DocumentNumber)
            .ToList();

        var areaByCategory = await errorCategoryAreaRepository.GetLookupDictionaryAsync(cancellationToken);
        var derivations = await derivationRepository.GetLatestForDocumentsAsync(
            legacySystemCode, businessUnitCode, withError.Select(i => i.DocumentNumber).ToList(), cancellationToken);

        var items = new List<DerivationQueueItemDto>(withError.Count);
        foreach (var invoice in withError)
        {
            var key = new InvoiceKey(invoice.LegacySystemCode, invoice.BusinessUnitCode, invoice.DocumentNumber,
                invoice.TransactionType, invoice.TransactionDate);

            // El error ya quedó indexado por la búsqueda en lote: no vuelve a ejecutar el reporte BI.
            // Se arma la entrada del modelo igual que en /intelligent-diagnostic para obtener la misma predicción.
            var error = await errorRepository.GetLatestAsync(key, cancellationToken);
            var prediction = await intelligentErrorClassifier.PredictAsync(new IntelligentErrorInput
            {
                OriginalErrorMessage = error?.OriginalErrorMessage ?? invoice.ErrorMessage!,
                LegacySystemCode = invoice.LegacySystemCode,
                BusinessUnitCode = invoice.BusinessUnitCode,
                TransactionType = error?.TransactionType ?? invoice.TransactionType,
                IntegrationOrigin = error?.LegacyCode,
                StgStatusRaw = error?.Status
            }, cancellationToken);

            var suggestedArea = prediction.IsAvailable && prediction.PredictedCategory is not null
                && areaByCategory.TryGetValue(prediction.PredictedCategory, out var area)
                    ? area.AreaName.Trim()
                    : null;

            items.Add(new DerivationQueueItemDto
            {
                LegacySystemCode = invoice.LegacySystemCode,
                BusinessUnitCode = invoice.BusinessUnitCode,
                BusinessUnitName = invoice.BusinessUnitName,
                DocumentNumber = invoice.DocumentNumber,
                TransactionType = invoice.TransactionType,
                TransactionDate = invoice.TransactionDate,
                CustomerName = invoice.CustomerName,
                LegacyAmount = invoice.LegacyAmount,
                ErrorMessage = error?.OriginalErrorMessage ?? invoice.ErrorMessage!,
                PredictionAvailable = prediction.IsAvailable,
                PredictedCategory = prediction.PredictedCategory,
                Confidence = prediction.Confidence,
                NeedsManualReview = prediction.NeedsManualReview,
                ModelVersion = prediction.ModelVersion,
                SuggestedAreaName = suggestedArea,
                Derivation = derivations.TryGetValue(invoice.DocumentNumber, out var d) ? ErrorAreaDerivationController.ToDto(d) : null
            });
        }

        await auditService.LogAsync(User.GetUserId().ToString(), User.GetUserEmail(), "DerivationQueue", legacySystemCode, businessUnitCode,
            documentNumber: null, result: "Consultado",
            details: $"Rango {dateFrom:yyyy-MM-dd} a {dateTo:yyyy-MM-dd}. {items.Count} facturas con error.", cancellationToken: cancellationToken);

        return Ok(new DerivationQueueDto { Items = items, Summary = BuildSummary(items) });
    }

    private static DerivationQueueSummaryDto BuildSummary(IReadOnlyList<DerivationQueueItemDto> items)
    {
        var confirmed = items.Count(i => i.Derivation is { WasAccepted: true });
        var reassigned = items.Count(i => i.Derivation is { WasAccepted: false });
        var decided = confirmed + reassigned;

        return new DerivationQueueSummaryDto
        {
            TotalErrors = items.Count,
            Pending = items.Count - decided,
            Confirmed = confirmed,
            Reassigned = reassigned,
            AcceptanceRate = decided == 0 ? null : (double)confirmed / decided,
            ByArea = items
                .Select(i => i.Derivation?.FinalAreaName ?? i.SuggestedAreaName ?? "Sin área sugerida")
                .GroupBy(a => a)
                .Select(g => new AreaCountDto { AreaName = g.Key, Count = g.Count() })
                .OrderByDescending(a => a.Count)
                .ToList()
        };
    }
}
