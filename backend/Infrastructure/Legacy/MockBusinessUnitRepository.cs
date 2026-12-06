using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Infrastructure.Persistence.MockData;

namespace tesis.Backend.Infrastructure.Legacy;

/// <inheritdoc cref="IBusinessUnitRepository"/>
public sealed class MockBusinessUnitRepository : IBusinessUnitRepository
{
    public Task<IReadOnlyList<BusinessUnitDto>> GetByLegacySystemAsync(string legacySystemCode, CancellationToken cancellationToken = default)
    {
        var legacySystem = MockDataSeed.LegacySystems.FirstOrDefault(l => string.Equals(l.Code, legacySystemCode, StringComparison.OrdinalIgnoreCase));

        if (legacySystem is null)
        {
            return Task.FromResult<IReadOnlyList<BusinessUnitDto>>([]);
        }

        var result = MockDataSeed.BusinessUnits
            .Where(bu => bu.LegacySystemId == legacySystem.Id && bu.IsActive)
            .Select(bu => new BusinessUnitDto { Code = bu.Code, DisplayName = bu.DisplayName, ErpOrganizationName = bu.ErpOrganizationName })
            .ToList();

        return Task.FromResult<IReadOnlyList<BusinessUnitDto>>(result);
    }

    public async Task<BusinessUnitDto?> GetAsync(string legacySystemCode, string businessUnitCode, CancellationToken cancellationToken = default)
    {
        var businessUnits = await GetByLegacySystemAsync(legacySystemCode, cancellationToken);
        return businessUnits.FirstOrDefault(bu => string.Equals(bu.Code, businessUnitCode, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<bool> ExistsAsync(string legacySystemCode, string businessUnitCode, CancellationToken cancellationToken = default)
        => await GetAsync(legacySystemCode, businessUnitCode, cancellationToken) is not null;

    public async Task<string?> ResolveErpOrganizationAsync(string legacySystemCode, string businessUnitCode, CancellationToken cancellationToken = default)
        => (await GetAsync(legacySystemCode, businessUnitCode, cancellationToken))?.ErpOrganizationName;
}
