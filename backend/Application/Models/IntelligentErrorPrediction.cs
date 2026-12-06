namespace tesis.Backend.Application.Models;

/// <summary>
/// Resultado emitido por el modelo de Machine Learning de clasificación de errores.
/// </summary>
public sealed class IntelligentErrorPrediction
{
    /// <summary>Indica si el modelo ML está activo y pudo procesar la predicción.</summary>
    public bool IsAvailable { get; init; }

    /// <summary>Categoría predicha para el error de integración.</summary>
    public string? PredictedCategory { get; init; }

    /// <summary>Confianza o score normalizado asociado a la categoría predicha (rango 0.0 a 1.0).</summary>
    public double Confidence { get; init; }

    /// <summary>Indica si la predicción tiene baja confianza o requiere confirmación por un analista humano.</summary>
    public bool NeedsManualReview { get; init; }

    /// <summary>Versión del modelo de Machine Learning que generó la inferencia.</summary>
    public string? ModelVersion { get; init; }

    /// <summary>Lista de las principales categorías estimadas con sus respectivos niveles de confianza.</summary>
    public IReadOnlyList<TopCategoryPrediction> TopPredictions { get; init; } = [];

    /// <summary>Advertencia o nota informativa complementaria.</summary>
    public string? Warning { get; init; }

    /// <summary>Motivo descriptivo si el modelo no estuvo disponible o no pudo clasificar.</summary>
    public string? Reason { get; init; }
}

/// <summary>
/// Representa una categoría candidata con su puntuación/confianza normalizada.
/// </summary>
public sealed class TopCategoryPrediction
{
    public required string Category { get; init; }
    public double Confidence { get; init; }
}
