using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Infrastructure.Persistence.MockData;

namespace tesis.Backend.Infrastructure.Legacy;

/// <inheritdoc cref="ILegacySystemRepository"/>
public sealed class MockLegacySystemRepository : ILegacySystemRepository
{
    public Task<IReadOnlyList<LegacySystemDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var result = MockDataSeed.LegacySystems
            .Where(l => l.IsActive)
            .Select(l => new LegacySystemDto { Code = l.Code, DisplayName = l.DisplayName })
            .ToList();

        return Task.FromResult<IReadOnlyList<LegacySystemDto>>(result);
    }

    public Task<bool> ExistsAsync(string legacySystemCode, CancellationToken cancellationToken = default)
    {
        var exists = MockDataSeed.LegacySystems.Any(l => l.IsActive && string.Equals(l.Code, legacySystemCode, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(exists);
    }
}
