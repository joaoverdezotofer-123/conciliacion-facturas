using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Application.Interfaces;

/// <summary>Persistencia de las decisiones humanas de derivación de área (tabla ErrorAreaDerivations).</summary>
public interface IErrorAreaDerivationRepository
{
    Task AddAsync(ErrorAreaDerivation derivation, CancellationToken cancellationToken = default);

    /// <summary>Guarda varias decisiones en una sola transacción (confirmación en lote desde la bandeja).</summary>
    Task AddRangeAsync(IReadOnlyList<ErrorAreaDerivation> derivations, CancellationToken cancellationToken = default);

    /// <summary>Decisión más reciente de cada documento indicado (clave: número de documento).</summary>
    Task<IReadOnlyDictionary<string, ErrorAreaDerivation>> GetLatestForDocumentsAsync(string legacySystemCode, string businessUnitCode,
        IReadOnlyCollection<string> documentNumbers, CancellationToken cancellationToken = default);

    /// <summary>Devuelve la decisión más reciente de la factura, o null si nunca se derivó.</summary>
    Task<ErrorAreaDerivation?> GetLatestAsync(string legacySystemCode, string businessUnitCode, string documentNumber,
        CancellationToken cancellationToken = default);
}
