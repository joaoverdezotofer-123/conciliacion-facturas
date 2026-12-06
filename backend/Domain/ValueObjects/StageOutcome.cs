using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Domain.ValueObjects;

/// <summary>
/// Resultado de evaluar una etapa individual (Legado, STG, Integración o ERP)
/// dentro de la trazabilidad de una transacción.
/// </summary>
public sealed record StageOutcome(
    bool Found,
    StageStatus Status,
    DateOnly? Date,
    string? Identifier,
    string? Message,
    IReadOnlyDictionary<string, string>? AdditionalData)
{
    public static StageOutcome NotFound() =>
        new(Found: false, Status: StageStatus.NotFound, Date: null, Identifier: null, Message: null, AdditionalData: null);
}
