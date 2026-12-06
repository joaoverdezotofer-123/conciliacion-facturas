using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Application.Models;

/// <summary>
/// Criterios de búsqueda de facturas. Sistema origen, unidad de negocio y rango de fechas son
/// obligatorios: el universo de análisis siempre parte del sistema legado delimitado por la
/// unidad de negocio.
/// </summary>
public sealed class InvoiceSearchCriteria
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
