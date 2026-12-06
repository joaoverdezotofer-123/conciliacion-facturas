using System.Text.RegularExpressions;
using tesis.Backend.Application.Interfaces;

namespace tesis.Backend.Application.Services;

/// <inheritdoc cref="IErrorTextNormalizer"/>
public sealed partial class ErrorTextNormalizer : IErrorTextNormalizer
{
    // Patrones de regex compilados para alto rendimiento y thread safety

    // Número de documento de facturación tipo fiscal (ej: 007-920-000192288 o 001-001-123456789)
    [GeneratedRegex(@"\b\d{3}-\d{3}-\d{6,9}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DocumentNumberRegex();

    // Fechas en formatos comunes (YYYY-MM-DD, DD/MM/YYYY, etc.)
    [GeneratedRegex(@"\b(?:\d{4}[-/]\d{1,2}[-/]\d{1,2}|\d{1,2}[-/]\d{1,2}[-/]\d{4})\b", RegexOptions.CultureInvariant)]
    private static partial Regex DateRegex();

    // Códigos alfanuméricos largos o IDs de ítem (ej: 063040-12, ITM-99482, 000382918)
    [GeneratedRegex(@"\b[A-Za-z0-9]+-[A-Za-z0-9]+\b|\b\d{5,}\b", RegexOptions.CultureInvariant)]
    private static partial Regex CodeOrIdentifierRegex();

    // Montos monetarios (ej: $1,234.50 o 1234.56 o $ 50.00)
    [GeneratedRegex(@"\$?\s*\b\d+[\.,]\d{2}\b", RegexOptions.CultureInvariant)]
    private static partial Regex AmountRegex();

    // Múltiples espacios en blanco o saltos de línea consecutivos
    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex MultipleWhitespaceRegex();

    // Caracteres de control no imprimibles
    [GeneratedRegex(@"[\x00-\x1F\x7F]", RegexOptions.CultureInvariant)]
    private static partial Regex ControlCharsRegex();

    public string Normalize(string? rawErrorMessage)
    {
        if (string.IsNullOrWhiteSpace(rawErrorMessage))
        {
            return string.Empty;
        }

        // 1. Eliminar caracteres de control
        var text = ControlCharsRegex().Replace(rawErrorMessage, " ");

        // 2. Normalizar a minúsculas
        text = text.ToLowerInvariant();

        // 3. Sustituir números de documento por token
        text = DocumentNumberRegex().Replace(text, " <DOC_NUM> ");

        // 4. Sustituir fechas por token
        text = DateRegex().Replace(text, " <DATE> ");

        // 5. Sustituir montos monetarios por token
        text = AmountRegex().Replace(text, " <AMOUNT> ");

        // 6. Sustituir identificadores/códigos largos por token
        text = CodeOrIdentifierRegex().Replace(text, " <CODE> ");

        // 7. Colapsar espacios múltiples y hacer trim
        text = MultipleWhitespaceRegex().Replace(text, " ").Trim();

        return text;
    }
}
