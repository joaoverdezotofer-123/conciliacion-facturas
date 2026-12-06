using tesis.Backend.Application.Models;

namespace tesis.Backend.Application.Interfaces;

/// <summary>Caso de uso de exportación a Excel del resultado de conciliación de facturas.</summary>
public interface IInvoiceExportService
{
    /// <summary>Genera el archivo Excel con TODO el filtro aplicado (no solo la página actual).</summary>
    Task<byte[]> ExportAsync(InvoiceSearchCriteria criteria, CancellationToken cancellationToken = default);
}
