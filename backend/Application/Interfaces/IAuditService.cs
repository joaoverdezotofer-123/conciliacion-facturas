using tesis.Backend.Application.DTOs;

namespace tesis.Backend.Application.Interfaces;

/// <summary>Caso de uso de registro y consulta de auditoría.</summary>
public interface IAuditService
{
    Task LogAsync(string userId, string userEmail, string action, string? legacySystemCode, string? businessUnitCode,
        string? documentNumber, string result, string? details = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AuditLogDto>> GetAllAsync(CancellationToken cancellationToken = default);
}
