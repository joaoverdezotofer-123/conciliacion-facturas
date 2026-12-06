using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Application.DTOs;

/// <summary>Filtro de búsqueda de facturas recibido desde el frontend (query string).</summary>
public sealed class InvoiceSearchFilterDto
{
    public required string LegacySystemCode { get; init; }
    public required string BusinessUnitCode { get; init; }
    public required DateOnly DateFrom { get; init; }
    public required DateOnly DateTo { get; init; }
    public string? DocumentNumber { get; init; }
    public string? CustomerIdentification { get; init; }
    public InvoiceFinalStatus? Status { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;
}
