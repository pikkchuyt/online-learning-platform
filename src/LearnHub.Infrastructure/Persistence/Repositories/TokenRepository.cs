using LearnHub.Domain.Entities;
using LearnHub.Domain.Interfaces;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Infrastructure.Persistence.Repositories;

public sealed class TokenRepository(AppDbContext db, TimeProvider clock) : ITokenRepository
{
    public Task<RefreshToken?> GetRefreshByHashAsync(string tokenHash, CancellationToken ct = default) =>
        db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public async Task<IReadOnlyList<RefreshToken>> GetActiveFamilyAsync(Guid familyId, CancellationToken ct = default) =>
        await db.RefreshTokens.Where(t => t.FamilyId == familyId && t.RevokedAt == null).ToListAsync(ct);

    public async Task<IReadOnlyList<RefreshToken>> GetActiveForUserAsync(Guid userId, CancellationToken ct = default) =>
        await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null).ToListAsync(ct);

    public async Task AddRefreshAsync(RefreshToken token, CancellationToken ct = default) =>
        await db.RefreshTokens.AddAsync(token, ct);

    public async Task AddRevokedAccessAsync(RevokedAccessToken token, CancellationToken ct = default)
    {
        if (!await db.RevokedAccessTokens.AnyAsync(t => t.Jti == token.Jti, ct))
        {
            await db.RevokedAccessTokens.AddAsync(token, ct);
        }
    }

    public Task<bool> IsAccessRevokedAsync(string jti, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return db.RevokedAccessTokens.AnyAsync(t => t.Jti == jti && t.ExpiresAt > now, ct);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
