namespace tesis.Backend.Application.DTOs;

/// <summary>Diferencia puntual encontrada entre el valor de un campo en Legado y en ERP.</summary>
public sealed class ReconciliationFieldDto
{
    public required string Field { get; init; }
    public required string? LegacyValue { get; init; }
    public required string? ErpValue { get; init; }
    public required bool Match { get; init; }

    /// <summary>Aclaración opcional, p. ej. que en una nota de crédito el ERP registra el mismo valor con signo contrario.</summary>
    public string? Note { get; init; }
}
