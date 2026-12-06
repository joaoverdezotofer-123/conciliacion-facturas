using tesis.Backend.Application.DTOs;

namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Catálogo de unidades de negocio, siempre delimitado por el sistema legado seleccionado
/// (selección en cascada: Sistema legado -&gt; Unidades de negocio).
/// </summary>
public interface IBusinessUnitRepository
{
    Task<IReadOnlyList<BusinessUnitDto>> GetByLegacySystemAsync(string legacySystemCode, CancellationToken cancellationToken = default);

    Task<BusinessUnitDto?> GetAsync(string legacySystemCode, string businessUnitCode, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(string legacySystemCode, string businessUnitCode, CancellationToken cancellationToken = default);

    /// <summary>Resuelve el nombre de organización ERP correspondiente a una unidad de negocio (ver <see cref="Domain.Entities.BusinessUnit.ErpOrganizationName"/>).</summary>
    Task<string?> ResolveErpOrganizationAsync(string legacySystemCode, string businessUnitCode, CancellationToken cancellationToken = default);
}
