using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Domain.Entities;

/// <summary>
/// Regla del catálogo de diagnóstico automatizado: asocia un patrón de texto de error con una
/// categoría, causa probable, acción recomendada y si permite reprocesamiento.
/// </summary>
public sealed class DiagnosticRule
{
    public required int Id { get; init; }
    public required string Pattern { get; init; }
    public required string Category { get; init; }
    public required string Description { get; init; }
    public required string ProbableCause { get; init; }
    public required string RecommendedAction { get; init; }
    public required ErrorSeverity Severity { get; init; }
    public required bool AllowsReprocessing { get; init; }
    public required bool IsActive { get; init; }
}
