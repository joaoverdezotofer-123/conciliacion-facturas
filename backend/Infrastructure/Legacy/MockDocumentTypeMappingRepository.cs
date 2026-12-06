using tesis.Backend.Application.Interfaces;
using tesis.Backend.Infrastructure.Persistence.MockData;

namespace tesis.Backend.Infrastructure.Legacy;

/// <inheritdoc cref="IDocumentTypeMappingRepository"/>
public sealed class MockDocumentTypeMappingRepository : IDocumentTypeMappingRepository
{
    public Task<string?> ResolveErpValueAsync(string legacySystemCode, string legacyValue, CancellationToken cancellationToken = default)
    {
        var legacySystem = MockDataSeed.LegacySystems.FirstOrDefault(l => string.Equals(l.Code, legacySystemCode, StringComparison.OrdinalIgnoreCase));

        if (legacySystem is null)
        {
            return Task.FromResult<string?>(null);
        }

        var mapping = MockDataSeed.DocumentTypeMappings.FirstOrDefault(m =>
            m.LegacySystemId == legacySystem.Id && m.IsActive &&
            string.Equals(m.LegacyValue, legacyValue, StringComparison.OrdinalIgnoreCase));

        return Task.FromResult(mapping?.ErpValue);
    }
}
