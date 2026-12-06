using System.Globalization;
using System.Text;

namespace tesis.Backend.Domain.Rules;

/// <summary>
/// Reconoce notas de crédito por el nombre del tipo de documento, tanto el del legado
/// ("Nota Crédito Fiscal", "Nota Crédito No Fiscal") como el del ERP ("NC_Fiscal", "NC_No Fiscal").
/// En el legado el total de una nota de crédito se guarda en positivo y en ERP en la nube en negativo:
/// es el mismo valor con el signo propio de una nota de crédito, no una diferencia.
/// </summary>
public static class CreditNoteRules
{
    public static bool IsCreditNote(string? documentType)
    {
        if (string.IsNullOrWhiteSpace(documentType))
        {
            return false;
        }

        var normalized = RemoveDiacritics(documentType).Trim().ToUpperInvariant();

        return normalized.StartsWith("NC_", StringComparison.Ordinal)
               || normalized.StartsWith("NC ", StringComparison.Ordinal)
               || normalized == "NC"
               || normalized.Contains("NOTA DE CREDITO", StringComparison.Ordinal)
               || normalized.Contains("NOTA CREDITO", StringComparison.Ordinal);
    }

    private static string RemoveDiacritics(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
