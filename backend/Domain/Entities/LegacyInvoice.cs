namespace tesis.Backend.Domain.Entities;

/// <summary>
/// Factura tal como existe en el sistema legado de origen. El sistema legado es el UNIVERSO
/// de análisis: toda factura que deba conciliarse, diagnosticarse o reprocesarse debe existir aquí primero.
/// </summary>
public sealed class LegacyInvoice
{
    public required string LegacyCode { get; init; }
    public required string BusinessUnitCode { get; init; }
    public required string BusinessUnitName { get; init; }

    /// <summary>Siempre string: nunca se deben eliminar los ceros iniciales (p. ej. "007-900-000268872").</summary>
    public required string DocumentNumber { get; init; }

    /// <summary>Tipo de documento tal como lo reporta el legado (texto libre, mapeable mediante <see cref="DocumentTypeMapping"/>).</summary>
    public required string TransactionType { get; init; }

    public required string CustomerIdentification { get; init; }
    public required string CustomerName { get; init; }
    public required DateOnly TransactionDate { get; init; }
    public required DateOnly AccountingDate { get; init; }
    public required string Currency { get; init; }
    public required decimal Subtotal { get; init; }
    public required decimal Tax { get; init; }
    public required decimal Discount { get; init; }
    public required decimal TotalAmount { get; init; }
}
