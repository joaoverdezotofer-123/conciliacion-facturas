using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Application.Interfaces;

/// <summary>Persistencia del registro de auditoría de acciones del sistema.</summary>
public interface IAuditRepository
{
    Task AddAsync(AuditLogEntry entry, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AuditLogEntry>> GetAllAsync(CancellationToken cancellationToken = default);
}
