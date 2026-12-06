using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Application.DTOs;

/// <summary>
/// Resultado del motor de conciliación: compara la información del sistema legado
/// contra ERP en la nube campo por campo (no solo existencia).
/// </summary>
public sealed class ReconciliationResultDto
{
    public required string LegacySystemCode { get; init; }
    public required string BusinessUnitCode { get; init; }
    public required string DocumentNumber { get; init; }
    public required bool IsReconciled { get; init; }
    public required InvoiceFinalStatus Status { get; init; }
    public required IReadOnlyDictionary<string, string> LegacyData { get; init; }
    public IReadOnlyDictionary<string, string>? ErpData { get; init; }
    public required IReadOnlyList<ReconciliationFieldDto> Differences { get; init; }
}
