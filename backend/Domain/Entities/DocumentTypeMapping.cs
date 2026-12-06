namespace tesis.Backend.Domain.Entities;

/// <summary>
/// Permite mapear el tipo de documento tal como lo reporta un sistema legado específico contra
/// el valor equivalente usado en ERP en la nube (por ejemplo, "FACT" en el legado corresponde a
/// "FISCAL_INVOICE" en ERP, y "NV" corresponde a "NON_FISCAL_INVOICE", distinguiendo factura fiscal
/// de factura no fiscal). Fase 1.1: el mapeo se resuelve mediante <see cref="Application.Interfaces.IDocumentTypeMappingRepository"/>
/// y se aplica de forma estricta en el campo "Tipo" de la conciliación (<see cref="Rules.InvoiceReconciliationComparer"/>).
/// Si no existe un mapeo activo para el sistema legado, se compara el valor legado crudo contra el valor ERP (fallback).
/// </summary>
public sealed class DocumentTypeMapping
{
    public required int Id { get; init; }
    public required int LegacySystemId { get; init; }
    public required string LegacyValue { get; init; }
    public required string ErpValue { get; init; }
    public required bool IsActive { get; init; }
}
