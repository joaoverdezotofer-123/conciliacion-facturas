using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Domain.Rules;

/// <summary>
/// Compara una factura del sistema legado contra su documento equivalente en ERP en la nube,
/// campo por campo, tal como exige la conciliación LEGADO vs ERP (nunca STG vs ERP).
/// </summary>
public static class InvoiceReconciliationComparer
{
    public readonly record struct FieldResult(string Field, string? LegacyValue, string? ErpValue, bool Match, string? Note = null);

    /// <summary>
    /// Compara Documento, Unidad de negocio (código legado traducido a organización ERP),
    /// Fecha, Total (en notas de crédito, el valor absoluto: ver <see cref="CreditNoteRules"/>) y Tipo. <paramref name="erpOrganizationName"/> es la organización ERP
    /// resuelta a partir de la <see cref="BusinessUnit"/> seleccionada. <paramref name="expectedErpDocumentType"/>
    /// es el valor ERP equivalente al tipo de documento del legado (factura fiscal vs. no fiscal u otras
    /// equivalencias parametrizadas en <see cref="DocumentTypeMapping"/>); si no se provee, se compara el
    /// valor crudo del legado directamente contra el de ERP.
    /// </summary>
    public static (bool IsReconciled, IReadOnlyList<FieldResult> Fields) Compare(
        LegacyInvoice legacy, ErpInvoice erp, string? erpOrganizationName, string? expectedErpDocumentType = null)
    {
        var expectedType = expectedErpDocumentType ?? legacy.TransactionType;

        // Una nota de crédito se guarda en positivo en el legado y en negativo en el ERP: es el mismo valor con el
        // signo propio de la nota de crédito, así que se comparan los valores absolutos y no se marca diferencia.
        var isCreditNote = CreditNoteRules.IsCreditNote(legacy.TransactionType)
                           || CreditNoteRules.IsCreditNote(expectedType)
                           || CreditNoteRules.IsCreditNote(erp.DocumentType);
        var totalMatches = isCreditNote
            ? ValueObjects.Money.AreEqual(Math.Abs(legacy.TotalAmount), Math.Abs(erp.Total))
            : ValueObjects.Money.AreEqual(legacy.TotalAmount, erp.Total);
        var signNote = isCreditNote && totalMatches && Math.Sign(legacy.TotalAmount) != Math.Sign(erp.Total)
            ? "Nota de crédito: el ERP registra el mismo valor con signo contrario; se comparan valores absolutos."
            : null;

        var fields = new List<FieldResult>
        {
            new("Documento", legacy.DocumentNumber, erp.DocumentNumber,
                string.Equals(legacy.DocumentNumber, erp.DocumentNumber, StringComparison.OrdinalIgnoreCase)),
            new("Unidad de negocio", erpOrganizationName, erp.Organization,
                erpOrganizationName is not null && string.Equals(erpOrganizationName, erp.Organization, StringComparison.OrdinalIgnoreCase)),
            new("Fecha", legacy.TransactionDate.ToString("yyyy-MM-dd"), erp.TransactionDate.ToString("yyyy-MM-dd"),
                legacy.TransactionDate == erp.TransactionDate),
            new("Total", legacy.TotalAmount.ToString("0.00"), erp.Total.ToString("0.00"), totalMatches, signNote),
            new("Tipo", legacy.TransactionType, erp.DocumentType,
                string.Equals(expectedType, erp.DocumentType, StringComparison.OrdinalIgnoreCase))
        };

        return (fields.All(f => f.Match), fields);
    }
}
