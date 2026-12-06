using Microsoft.EntityFrameworkCore;
using tesis.Backend.Application.Interfaces;
using tesis.Backend.Domain.Entities;
using tesis.Backend.Domain.Enums;

namespace tesis.Backend.Infrastructure.Persistence;

/// <inheritdoc cref="IUserRepository"/>
public sealed class EfUserRepository(AppDbContext dbContext) : IUserRepository
{
    public async Task<AppUser?> GetByEmailHashAsync(string emailHash, CancellationToken cancellationToken = default) =>
        await dbContext.Users.FirstOrDefaultAsync(u => u.EmailHash == emailHash, cancellationToken);

    public async Task<AppUser?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Users.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public async Task<IReadOnlyList<AppUser>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Users.OrderBy(u => u.CreatedAtUtc).ToListAsync(cancellationToken);

    public async Task<int> CountActiveAdministratorsAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Users.CountAsync(u => u.IsActive && u.Role == ApplicationRole.Administrador, cancellationToken);

    public async Task<int> CountAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Users.CountAsync(cancellationToken);

    public async Task AddAsync(AppUser user, CancellationToken cancellationToken = default)
    {
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(AppUser user, CancellationToken cancellationToken = default)
    {
        dbContext.Users.Update(user);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
