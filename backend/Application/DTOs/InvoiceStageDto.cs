using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Application.DTOs;

/// <summary>Estado individual de una etapa dentro de la trazabilidad (Legado, STG, Integración/Error, ERP).</summary>
public sealed class InvoiceStageDto
{
    public required bool Found { get; init; }
    public required StageStatus Status { get; init; }
    public DateOnly? Date { get; init; }
    public string? Identifier { get; init; }
    public string? Message { get; init; }
    public IReadOnlyDictionary<string, string>? AdditionalData { get; init; }
}
