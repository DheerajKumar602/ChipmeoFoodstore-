using FoodstoreApi.Core.Entities;
using FoodstoreApi.Infrastructure.Data;
using FoodstoreApi.Usecase.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace FoodstoreApi.Infrastructure.Repositories;

public sealed class RefreshTokenRepository(StoreDbContext context) : IRefreshTokenRepository
{
    public Task<RefreshToken?> GetActiveAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        context.RefreshTokens.Include(token => token.User)
            .SingleOrDefaultAsync(token => token.Token == tokenHash && token.RevokedAt == null && token.ExpiresAt > DateTime.UtcNow, cancellationToken);

    public async Task AddAsync(RefreshToken token, CancellationToken cancellationToken = default)
    {
        await context.RefreshTokens.AddAsync(token, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task RevokeAsync(RefreshToken token, CancellationToken cancellationToken = default)
    {
        token.RevokedAt = DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);
    }
}
