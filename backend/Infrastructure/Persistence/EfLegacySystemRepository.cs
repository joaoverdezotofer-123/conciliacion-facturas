using Microsoft.EntityFrameworkCore;
using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;

namespace tesis.Backend.Infrastructure.Persistence;

/// <inheritdoc cref="ILegacySystemRepository"/>
/// <remarks>
/// Catálogo real (Fase 2), persistido en la base propia del aplicativo (SQL Server local
/// "ConciliacionFacturas", tabla "LegacySystems"). Sembrado inicialmente con LEGACY_SYS (ver <c>Program.cs</c>).
/// </remarks>
public sealed class EfLegacySystemRepository(AppDbContext dbContext) : ILegacySystemRepository
{
    public async Task<IReadOnlyList<LegacySystemDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.LegacySystems
            .Where(l => l.IsActive)
            .OrderBy(l => l.DisplayName)
            .Select(l => new LegacySystemDto { Code = l.Code, DisplayName = l.DisplayName })
            .ToListAsync(cancellationToken);

    public async Task<bool> ExistsAsync(string legacySystemCode, CancellationToken cancellationToken = default) =>
        await dbContext.LegacySystems.AnyAsync(l => l.IsActive && l.Code == legacySystemCode, cancellationToken);
}
