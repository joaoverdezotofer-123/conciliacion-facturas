namespace tesis.Backend.Domain.Entities;

/// <summary>
/// Documento tal como fue creado en ERP en la nube, obtenido conceptualmente mediante el reporte
/// BI de documentos ERP. ERP determina si la factura finalmente fue creada en destino.
/// </summary>
public sealed class ErpInvoice
{
    /// <summary>Nombre de la organización ERP (equivalente a la unidad de negocio, ver <see cref="BusinessUnit.ErpOrganizationName"/>).</summary>
    public required string Organization { get; init; }

    public required string Origin { get; init; }
    public required string DocumentType { get; init; }
    public required DateOnly TransactionDate { get; init; }
    public required string DocumentNumber { get; init; }
    public required string ErpTransactionNumber { get; init; }
    public required string CustomerName { get; init; }
    public required string BeneficiaryName { get; init; }
    public required decimal Subtotal { get; init; }
    public required decimal Tax { get; init; }
    public required decimal Discount1 { get; init; }
    public required decimal Discount2 { get; init; }
    public required decimal Total { get; init; }
    public required DateOnly AccountingDate { get; init; }
}
