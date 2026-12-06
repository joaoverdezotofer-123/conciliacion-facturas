using Microsoft.EntityFrameworkCore;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Infrastructure.Persistence;

/// <inheritdoc cref="IDiagnosticRuleRepository"/>
public sealed class EfDiagnosticRuleRepository(AppDbContext dbContext) : IDiagnosticRuleRepository
{
    public async Task<IReadOnlyList<DiagnosticRule>> GetActiveAsync(CancellationToken cancellationToken = default) =>
        await dbContext.DiagnosticRules
            .Where(r => r.IsActive)
            .OrderBy(r => r.Id)
            .ToListAsync(cancellationToken);
}
