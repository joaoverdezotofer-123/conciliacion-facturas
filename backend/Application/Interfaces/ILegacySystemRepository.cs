using tesis.Backend.Application.DTOs;

namespace tesis.Backend.Application.Interfaces;

/// <summary>Catálogo de sistemas legados disponibles (combo "Sistema origen").</summary>
public interface ILegacySystemRepository
{
    Task<IReadOnlyList<LegacySystemDto>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(string legacySystemCode, CancellationToken cancellationToken = default);
}
