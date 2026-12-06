using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Application.DTOs;

/// <summary>Fila resumen de la tabla principal de facturas.</summary>
public sealed class InvoiceSummaryDto
{
    public required string LegacySystemCode { get; init; }
    public required string BusinessUnitCode { get; init; }
    public required string BusinessUnitName { get; init; }
    public required string DocumentNumber { get; init; }
    public required string TransactionType { get; init; }
    public required string CustomerIdentification { get; init; }
    public required string CustomerName { get; init; }
    public required DateOnly TransactionDate { get; init; }
    public required decimal LegacyAmount { get; init; }

    public required bool IsExtractedToStg { get; init; }
    public string? StgStatusRaw { get; init; }

    public required bool ExistsInErp { get; init; }
    public string? ErpTransactionNumber { get; init; }
    public decimal? ErpAmount { get; init; }

    public required InvoiceFinalStatus FinalStatus { get; init; }
    public required bool HasError { get; init; }
    public string? ErrorMessage { get; init; }
    public required bool CanReprocess { get; init; }
}
