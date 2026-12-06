namespace tesis.Backend.Domain.Entities;

/// <summary>
/// Registro del reporte BI de errores: explica por qué una factura no llegó correctamente a ERP en la nube.
/// </summary>
public sealed class ErpInvoiceError
{
    public required string BusinessUnitCode { get; init; }
    public required string DocumentNumber { get; init; }
    public required DateOnly InvoiceDate { get; init; }
    public required string LegacyCode { get; init; }
    public required string TransactionType { get; init; }
    public required string CustomerName { get; init; }
    public required string CustomerIdentification { get; init; }
    public required string Status { get; init; }
    public required string OriginalErrorMessage { get; init; }
    public required DateTimeOffset LastUpdateDate { get; init; }
    public string? ErpTransactionNumber { get; init; }
    public DateOnly? ErpTransactionDate { get; init; }
}
