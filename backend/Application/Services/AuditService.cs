using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Application.Services;

/// <inheritdoc cref="IAuditService"/>
public sealed class AuditService(IAuditRepository auditRepository) : IAuditService
{
    public async Task LogAsync(string userId, string userEmail, string action, string? legacySystemCode, string? businessUnitCode,
        string? documentNumber, string result, string? details = null, CancellationToken cancellationToken = default)
    {
        var entry = new AuditLogEntry
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            UserEmail = userEmail,
            Action = action,
            LegacySystemCode = legacySystemCode,
            BusinessUnitCode = businessUnitCode,
            DocumentNumber = documentNumber,
            Result = result,
            Details = details,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await auditRepository.AddAsync(entry, cancellationToken);
    }

    public async Task<IReadOnlyList<AuditLogDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var entries = await auditRepository.GetAllAsync(cancellationToken);

        return entries.Select(e => new AuditLogDto
        {
            Id = e.Id,
            UserId = e.UserId,
            UserEmail = e.UserEmail,
            Action = e.Action,
            LegacySystemCode = e.LegacySystemCode,
            BusinessUnitCode = e.BusinessUnitCode,
            DocumentNumber = e.DocumentNumber,
            PreviousStatus = e.PreviousStatus,
            NewStatus = e.NewStatus,
            Result = e.Result,
            Details = e.Details,
            IpAddress = e.IpAddress,
            CreatedAt = e.CreatedAt
        }).ToList();
    }
}
