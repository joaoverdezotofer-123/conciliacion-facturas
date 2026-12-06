using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Repositorio del reporte BI de errores: explica por qué una factura no llegó correctamente a ERP.
/// El matching siempre se realiza mediante <see cref="InvoiceKey"/>, nunca solamente por documento.
/// </summary>
public interface IErpInvoiceErrorRepository
{
    Task<ErpInvoiceError?> GetLatestAsync(InvoiceKey key, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Busca todos los errores de integración en un rango de fechas, unidad de negocio y opcionalmente documento.
    /// </summary>
    Task<IReadOnlyList<ErpInvoiceError>> SearchAsync(
        DateOnly dateFrom,
        DateOnly dateTo,
        string businessUnitCode,
        string? documentNumber = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Trae TODOS los errores de integración para un rango de fechas y unidad de negocio (SIN documento específico).
    /// Usado en prefetch durante búsquedas en lote para evitar N+1 queries.
    /// </summary>
    Task<IReadOnlyList<ErpInvoiceError>> SearchByDateRangeAsync(
        DateOnly dateFrom,
        DateOnly dateTo,
        string businessUnitCode,
        CancellationToken cancellationToken = default);
}
