using Microsoft.EntityFrameworkCore;
using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;

namespace tesis.Backend.Infrastructure.Persistence;

/// <inheritdoc cref="IBusinessUnitRepository"/>
/// <remarks>
/// Catálogo real (Fase 2), persistido en la base propia del aplicativo (SQL Server local
/// "ConciliacionFacturas", tabla "BusinessUnits"). Sembrado inicialmente con las unidades de negocio de
/// LEGACY_SYS (ver <c>Program.cs</c>). <see cref="BusinessUnitDto.ErpOrganizationName"/> es un
/// valor provisional (igual al nombre de la unidad) hasta que se integre el mapeo real contra
/// las organizaciones de ERP en la nube (hoy Mock, ver <c>Infrastructure/CloudErp</c>).
/// </remarks>
public sealed class EfBusinessUnitRepository(AppDbContext dbContext) : IBusinessUnitRepository
{
    public async Task<IReadOnlyList<BusinessUnitDto>> GetByLegacySystemAsync(string legacySystemCode, CancellationToken cancellationToken = default) =>
        await dbContext.BusinessUnits
            .Join(dbContext.LegacySystems, bu => bu.LegacySystemId, l => l.Id, (bu, l) => new { bu, l })
            .Where(x => x.bu.IsActive && x.l.Code == legacySystemCode)
            .OrderBy(x => x.bu.DisplayName)
            .Select(x => new BusinessUnitDto
            {
                Code = x.bu.Code,
                DisplayName = x.bu.DisplayName,
                ErpOrganizationName = x.bu.ErpOrganizationName
            })
            .ToListAsync(cancellationToken);

    public async Task<BusinessUnitDto?> GetAsync(string legacySystemCode, string businessUnitCode, CancellationToken cancellationToken = default)
    {
        var businessUnits = await GetByLegacySystemAsync(legacySystemCode, cancellationToken);
        return businessUnits.FirstOrDefault(bu => string.Equals(bu.Code, businessUnitCode, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<bool> ExistsAsync(string legacySystemCode, string businessUnitCode, CancellationToken cancellationToken = default) =>
        await GetAsync(legacySystemCode, businessUnitCode, cancellationToken) is not null;

    public async Task<string?> ResolveErpOrganizationAsync(string legacySystemCode, string businessUnitCode, CancellationToken cancellationToken = default) =>
        (await GetAsync(legacySystemCode, businessUnitCode, cancellationToken))?.ErpOrganizationName;
}
