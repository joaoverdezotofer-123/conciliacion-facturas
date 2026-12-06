namespace tesis.Backend.Application.DTOs;

/// <summary>
/// Contrato DTO expuesto al frontend con el diagnóstico inteligente del error.
/// </summary>
public sealed class IntelligentErrorPredictionDto
{
    public bool IsAvailable { get; init; }
    public string? PredictedCategory { get; init; }
    public double Confidence { get; init; }
    public bool NeedsManualReview { get; init; }
    public string? ModelVersion { get; init; }
    public IReadOnlyList<TopCategoryPredictionDto> TopPredictions { get; init; } = [];
    public string? Warning { get; init; }
    public string? Reason { get; init; }

    /// <summary>Área institucional sugerida para atender este error según la categoría predicha por el modelo.</summary>
    public ErrorCategoryAreaDto? SuggestedArea { get; set; }
}

public sealed class TopCategoryPredictionDto
{
    public string Category { get; init; } = string.Empty;
    public double Confidence { get; init; }
}

/// <summary>
/// DTO para recibir la retroalimentación humana sobre la precisión de la predicción inteligente.
/// </summary>
public sealed class IntelligentDiagnosticFeedbackDto
{
    public string? ModelVersion { get; init; }
    public string? PredictedCategory { get; init; }
    public double Confidence { get; init; }
    public bool WasCorrect { get; init; }
    public string? CorrectedCategory { get; init; }
}
