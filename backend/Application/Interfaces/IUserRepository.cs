using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Application.Interfaces;

/// <summary>Acceso a los usuarios locales persistidos (Fase 1.2). Implementación real: <c>EfUserRepository</c> (SQLite).</summary>
public interface IUserRepository
{
    Task<AppUser?> GetByEmailHashAsync(string emailHash, CancellationToken cancellationToken = default);
    Task<AppUser?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AppUser>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<int> CountActiveAdministratorsAsync(CancellationToken cancellationToken = default);
    Task<int> CountAsync(CancellationToken cancellationToken = default);
    Task AddAsync(AppUser user, CancellationToken cancellationToken = default);
    Task UpdateAsync(AppUser user, CancellationToken cancellationToken = default);
}
