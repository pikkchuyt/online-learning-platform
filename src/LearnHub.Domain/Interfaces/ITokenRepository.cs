using LearnHub.Domain.Entities;

namespace LearnHub.Domain.Interfaces;

public interface ITokenRepository
{
    Task<RefreshToken?> GetRefreshByHashAsync(string tokenHash, CancellationToken ct = default);
    Task<IReadOnlyList<RefreshToken>> GetActiveFamilyAsync(Guid familyId, CancellationToken ct = default);
    Task<IReadOnlyList<RefreshToken>> GetActiveForUserAsync(Guid userId, CancellationToken ct = default);
    Task AddRefreshAsync(RefreshToken token, CancellationToken ct = default);
    Task AddRevokedAccessAsync(RevokedAccessToken token, CancellationToken ct = default);
    Task<bool> IsAccessRevokedAsync(string jti, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}
