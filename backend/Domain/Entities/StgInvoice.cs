namespace tesis.Backend.Domain.Entities;

/// <summary>
/// Registro de una factura dentro de STG (SQL Server), la cola de transacciones intermedia entre
/// el sistema legado y la integración hacia ERP en la nube. STG NO define el universo de facturas;
/// solamente permite determinar si una factura del legado ya fue EXTRAÍDA.
/// </summary>
public sealed class StgInvoice
{
    public required string Id { get; init; }
    public required string LegacyCode { get; init; }
    public required string BusinessUnitCode { get; init; }
    public required string DocumentNumber { get; init; }
    public required string IntegrationOrigin { get; init; }
    public required string CustomerIdentification { get; init; }
    public required DateOnly TransactionDate { get; init; }
    public required decimal TotalAmount { get; init; }

    /// <summary>
    /// Tipo de transacción tal como lo reporta STG (por ejemplo "FACTURA", "NOTA_CREDITO"). Parte
    /// de la clave real de cruce junto con Legado + Unidad de negocio + Documento: un mismo
    /// FacturaLegado puede existir con más de un TipoTransaccion (p. ej. una factura y su nota de
    /// crédito asociada).
    /// </summary>
    public required string TransactionType { get; init; }

    /// <summary>Código de estado crudo tal como lo reporta STG (por ejemplo "P"). No interpretar todavía sin mapping real.</summary>
    public required string StgStatusRaw { get; init; }

    public required DateOnly LoadDate { get; init; }
    public DateOnly? ProcessDate { get; init; }
}
