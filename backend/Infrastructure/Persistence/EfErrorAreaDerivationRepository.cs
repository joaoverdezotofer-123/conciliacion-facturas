using Microsoft.EntityFrameworkCore;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Infrastructure.Persistence;

/// <inheritdoc cref="IErrorAreaDerivationRepository"/>
public sealed class EfErrorAreaDerivationRepository(AppDbContext dbContext) : IErrorAreaDerivationRepository
{
    public async Task AddAsync(ErrorAreaDerivation derivation, CancellationToken cancellationToken = default)
    {
        dbContext.ErrorAreaDerivations.Add(derivation);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task AddRangeAsync(IReadOnlyList<ErrorAreaDerivation> derivations, CancellationToken cancellationToken = default)
    {
        dbContext.ErrorAreaDerivations.AddRange(derivations);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, ErrorAreaDerivation>> GetLatestForDocumentsAsync(string legacySystemCode, string businessUnitCode,
        IReadOnlyCollection<string> documentNumbers, CancellationToken cancellationToken = default)
    {
        var latest = new Dictionary<string, ErrorAreaDerivation>(StringComparer.OrdinalIgnoreCase);

        // Lotes de 500 para no exceder el límite de parámetros de SQL Server en el IN (...).
        foreach (var batch in documentNumbers.Distinct(StringComparer.OrdinalIgnoreCase).Chunk(500))
        {
            var rows = await dbContext.ErrorAreaDerivations
                .AsNoTracking()
                .Where(d => d.LegacySystemCode == legacySystemCode
                            && d.BusinessUnitCode == businessUnitCode
                            && batch.Contains(d.DocumentNumber))
                .ToListAsync(cancellationToken);

            foreach (var row in rows)
            {
                if (!latest.TryGetValue(row.DocumentNumber, out var current)
                    || row.DecidedAtUtc > current.DecidedAtUtc
                    || (row.DecidedAtUtc == current.DecidedAtUtc && row.Id > current.Id))
                {
                    latest[row.DocumentNumber] = row;
                }
            }
        }

        return latest;
    }

    public Task<ErrorAreaDerivation?> GetLatestAsync(string legacySystemCode, string businessUnitCode, string documentNumber,
        CancellationToken cancellationToken = default) =>
        dbContext.ErrorAreaDerivations
            .AsNoTracking()
            .Where(d => d.LegacySystemCode == legacySystemCode
                        && d.BusinessUnitCode == businessUnitCode
                        && d.DocumentNumber == documentNumber)
            .OrderByDescending(d => d.DecidedAtUtc)
            .ThenByDescending(d => d.Id)
            .FirstOrDefaultAsync(cancellationToken);
}
