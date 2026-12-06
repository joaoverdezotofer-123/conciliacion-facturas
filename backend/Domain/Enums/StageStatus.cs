namespace tesis.Backend.Domain.Enums;

/// <summary>
/// Estado individual de una etapa dentro de la trazabilidad de una transacción
/// (Legado, STG, Integración, ERP).
/// </summary>
public enum StageStatus
{
    Ok,
    Error,
    Pending,
    NotFound
}
