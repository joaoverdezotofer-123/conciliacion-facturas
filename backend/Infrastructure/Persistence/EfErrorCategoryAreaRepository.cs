using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;

namespace tesis.Backend.Infrastructure.Persistence;

/// <inheritdoc cref="IErrorCategoryAreaRepository"/>
public sealed class EfErrorCategoryAreaRepository(AppDbContext dbContext, IMemoryCache cache) : IErrorCategoryAreaRepository
{
    private const string CacheKey = "ErrorCategoryAreas_Active";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public async Task<IReadOnlyList<ErrorCategoryArea>> GetAllActiveAsync(CancellationToken cancellationToken = default)
    {
        if (cache.TryGetValue<IReadOnlyList<ErrorCategoryArea>>(CacheKey, out var cached) && cached is not null)
        {
            return cached;
        }

        var list = await dbContext.ErrorCategoryAreas
            .AsNoTracking()
            .Where(a => a.IsActive)
            .OrderBy(a => a.AreaName)
            .ToListAsync(cancellationToken);

        cache.Set(CacheKey, list, CacheDuration);
        return list;
    }

    public async Task<ErrorCategoryArea?> GetByCategoryCodeAsync(string? categoryCode, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(categoryCode))
        {
            return null;
        }

        var dict = await GetLookupDictionaryAsync(cancellationToken);
        return dict.TryGetValue(categoryCode.Trim(), out var area) ? area : null;
    }

    public async Task<Dictionary<string, ErrorCategoryArea>> GetLookupDictionaryAsync(CancellationToken cancellationToken = default)
    {
        var all = await GetAllActiveAsync(cancellationToken);
        var dict = new Dictionary<string, ErrorCategoryArea>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in all)
        {
            dict[item.CategoryCode] = item;
        }

        return dict;
    }
}
