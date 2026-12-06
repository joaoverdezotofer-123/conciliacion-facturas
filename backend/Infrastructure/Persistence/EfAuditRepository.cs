using Microsoft.EntityFrameworkCore;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Infrastructure.Persistence;

/// <inheritdoc cref="IAuditRepository"/>
public sealed class EfAuditRepository(AppDbContext dbContext) : IAuditRepository
{
    public async Task AddAsync(AuditLogEntry entry, CancellationToken cancellationToken = default)
    {
        dbContext.AuditLogEntries.Add(entry);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditLogEntry>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.AuditLogEntries.OrderByDescending(e => e.CreatedAt).ToListAsync(cancellationToken);
}
