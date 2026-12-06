using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Application.DTOs;

/// <summary>
/// Resultado del módulo de diagnóstico automatizado basado en reglas, a partir
/// del texto de un error de integración.
/// </summary>
public sealed class DiagnosticResultDto
{
    public required string OriginalError { get; init; }
    public required bool HasMatch { get; init; }
    public required string Category { get; init; }
    public required string Description { get; init; }
    public required string ProbableCause { get; init; }
    public required string RecommendedAction { get; init; }
    public required ErrorSeverity Severity { get; init; }
    public required bool AllowsReprocessing { get; init; }
    public string? MatchedRule { get; init; }

    /// <summary>Área institucional sugerida para atender este error según la categoría configurada.</summary>
    public ErrorCategoryAreaDto? SuggestedArea { get; set; }
}
