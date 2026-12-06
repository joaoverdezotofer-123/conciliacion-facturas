namespace tesis.Backend.Domain.Entities;

/// <summary>
/// Registro de auditoría de acciones realizadas por los usuarios sobre el sistema
/// (consultas de facturas, exportaciones, diagnósticos, validaciones y reprocesos individuales o masivos).
/// No debe almacenar contraseñas, tokens ni información sensible.
/// </summary>
public sealed class AuditLogEntry
{
    public required Guid Id { get; init; }
    public required string UserId { get; init; }
    public required string UserEmail { get; init; }
    public required string Action { get; init; }
    public string? LegacySystemCode { get; init; }
    public string? BusinessUnitCode { get; init; }
    public string? DocumentNumber { get; init; }
    public string? PreviousStatus { get; init; }
    public string? NewStatus { get; init; }
    public required string Result { get; init; }
    public string? Details { get; init; }
    public string? IpAddress { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
}
