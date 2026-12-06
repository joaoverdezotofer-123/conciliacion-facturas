using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Application.Interfaces;

/// <summary>
/// Repositorio para consultar el catálogo paramétrico de áreas sugeridas de atención por categoría de error.
/// </summary>
public interface IErrorCategoryAreaRepository
{
    Task<IReadOnlyList<ErrorCategoryArea>> GetAllActiveAsync(CancellationToken cancellationToken = default);
    Task<ErrorCategoryArea?> GetByCategoryCodeAsync(string? categoryCode, CancellationToken cancellationToken = default);
    Task<Dictionary<string, ErrorCategoryArea>> GetLookupDictionaryAsync(CancellationToken cancellationToken = default);
}
