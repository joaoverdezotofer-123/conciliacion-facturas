namespace tesis.Backend.Common.Extensions;

/// <summary>Extensiones de texto utilizadas por el motor de diagnóstico basado en reglas.</summary>
public static class StringExtensions
{
    public static bool ContainsIgnoreCase(this string source, string value)
        => source.Contains(value, StringComparison.OrdinalIgnoreCase);
}
