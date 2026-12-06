using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Models;
using tesis.Backend.Domain.ValueObjects;

namespace tesis.Backend.Application.Interfaces;

/// <summary>Caso de uso de búsqueda y consulta de facturas.</summary>
public interface IInvoiceService
{
    Task<PagedResultDto<InvoiceSummaryDto>> SearchAsync(InvoiceSearchCriteria criteria, CancellationToken cancellationToken = default);

    /// <summary>Igual que <see cref="SearchAsync"/> pero sin paginar (usado para exportación a Excel).</summary>
    Task<IReadOnlyList<InvoiceSummaryDto>> SearchAllAsync(InvoiceSearchCriteria criteria, CancellationToken cancellationToken = default);

    Task<InvoiceSummaryDto?> GetAsync(InvoiceKey key, CancellationToken cancellationToken = default);
}
