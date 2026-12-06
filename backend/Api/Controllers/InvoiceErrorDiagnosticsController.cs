using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Api.Controllers;

/// <summary>Diagnóstico de errores de integración en ERP en la nube (Fase 1.3).</summary>
[ApiController]
[Route("api/invoices/errors")]
[Authorize]
public sealed class InvoiceErrorDiagnosticsController(IErpInvoiceErrorRepository errorRepository) : ControllerBase
{
    /// <summary>
    /// Obtiene el último error registrado de integración para una factura específica.
    /// Consulta el reporte BI "RP_Estado_Facturas_Integracion" en ERP en la nube.
    /// </summary>
    /// <param name="legacyCode">Código del sistema legado (p. ej. "LEGACY_SYS")</param>
    /// <param name="businessUnitCode">Código de la unidad de negocio (p. ej. "03")</param>
    /// <param name="documentNumber">Número de la factura en el sistema legado</param>
    /// <param name="cancellationToken"></param>
    /// <returns>El error más reciente de integración, o null si no hay errores</returns>
    [HttpGet("{legacyCode}/{businessUnitCode}/{documentNumber}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> GetLatestError(
        string legacyCode,
        string businessUnitCode,
        string documentNumber,
        CancellationToken cancellationToken)
    {
        var key = new InvoiceKey(legacyCode, businessUnitCode, documentNumber);
        var error = await errorRepository.GetLatestAsync(key, cancellationToken);

        if (error is null)
        {
            return NotFound(new { message = "No hay errores registrados para esta factura" });
        }

        return Ok(new
        {
            businessUnitCode = error.BusinessUnitCode,
            documentNumber = error.DocumentNumber,
            invoiceDate = error.InvoiceDate,
            legacyCode = error.LegacyCode,
            transactionType = error.TransactionType,
            customerName = error.CustomerName,
            customerIdentification = error.CustomerIdentification,
            status = error.Status,
            errorMessage = error.OriginalErrorMessage,
            lastUpdateDate = error.LastUpdateDate,
            erpTransactionNumber = error.ErpTransactionNumber,
            erpTransactionDate = error.ErpTransactionDate
        });
    }

    /// <summary>
    /// Busca todos los errores de integración en un rango de fechas y unidad de negocio.
    /// </summary>
    /// <param name="businessUnitCode">Código de la unidad de negocio</param>
    /// <param name="dateFrom">Fecha inicio (formato: yyyy-MM-dd)</param>
    /// <param name="dateTo">Fecha fin (formato: yyyy-MM-dd)</param>
    /// <param name="documentNumber">Número de factura (opcional, para filtrar un documento específico)</param>
    /// <param name="cancellationToken"></param>
    /// <returns>Lista de errores encontrados</returns>
    [HttpGet("search")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult> SearchErrors(
        [FromQuery] string businessUnitCode,
        [FromQuery] string dateFrom,
        [FromQuery] string dateTo,
        [FromQuery] string? documentNumber = null,
        CancellationToken cancellationToken = default)
    {
        if (!DateOnly.TryParse(dateFrom, out var startDate) || !DateOnly.TryParse(dateTo, out var endDate))
        {
            return BadRequest(new { message = "Formato de fecha inválido. Use yyyy-MM-dd" });
        }

        var errors = await errorRepository.SearchAsync(startDate, endDate, businessUnitCode, documentNumber, cancellationToken);

        return Ok(errors.Select(e => new
        {
            businessUnitCode = e.BusinessUnitCode,
            documentNumber = e.DocumentNumber,
            invoiceDate = e.InvoiceDate,
            legacyCode = e.LegacyCode,
            transactionType = e.TransactionType,
            customerName = e.CustomerName,
            customerIdentification = e.CustomerIdentification,
            status = e.Status,
            errorMessage = e.OriginalErrorMessage,
            lastUpdateDate = e.LastUpdateDate,
            erpTransactionNumber = e.ErpTransactionNumber,
            erpTransactionDate = e.ErpTransactionDate
        }).ToList());
    }
}
