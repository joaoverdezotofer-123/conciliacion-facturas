using Microsoft.EntityFrameworkCore;
using tesis.Backend.Application.Interfaces;

namespace tesis.Backend.Infrastructure.Persistence;

/// <summary>
/// Implementación real de <see cref="IDocumentTypeMappingRepository"/> contra la tabla
/// <c>DocumentTypeMappings</c> en <c>ConciliacionFacturas</c>. Consulta en BD, no en mock.
/// </summary>
public sealed class SqlServerDocumentTypeMappingRepository(AppDbContext dbContext) : IDocumentTypeMappingRepository
{
    public async Task<string?> ResolveErpValueAsync(string legacySystemCode, string legacyValue, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(legacySystemCode) || string.IsNullOrWhiteSpace(legacyValue))
        {
            return null;
        }

        // Resuelve el ID del sistema legado a partir del código.
        var legacySystem = await dbContext.LegacySystems
            .AsNoTracking()
            .FirstOrDefaultAsync(
                l => l.Code == legacySystemCode.Trim(),
                cancellationToken);

        if (legacySystem is null)
        {
            return null;
        }

        // Busca el mapeo.
        var mapping = await dbContext.DocumentTypeMappings
            .AsNoTracking()
            .FirstOrDefaultAsync(
                m => m.LegacySystemId == legacySystem.Id
                     && m.LegacyValue == legacyValue.Trim()
                     && m.IsActive,
                cancellationToken);

        return mapping?.ErpValue;
    }
}
