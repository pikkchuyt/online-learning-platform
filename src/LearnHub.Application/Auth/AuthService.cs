using System.Security.Cryptography;
using System.Text;

using LearnHub.Domain.Entities;
using LearnHub.Domain.Enums;
using LearnHub.Domain.Exceptions;
using LearnHub.Domain.Interfaces;

namespace LearnHub.Application.Auth;

public interface IAuthService
{
    Task<UserProfileDto> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<TokenResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<TokenResponse> RefreshAsync(RefreshRequest request, CancellationToken ct = default);
    Task LogoutAsync(Guid userId, string accessJti, DateTime accessExpiresAt, string? refreshToken, CancellationToken ct = default);
    Task<UserProfileDto> GetProfileAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Знаходить або створює користувача для акаунта зовнішнього провайдера.</summary>
    Task<Guid> ResolveExternalUserAsync(ExternalIdentity identity, CancellationToken ct = default);

    /// <summary>Видає пару токенів користувачу, який щойно пройшов вхід через провайдера.</summary>
    Task<TokenResponse> IssueForUserAsync(Guid userId, CancellationToken ct = default);
}

public sealed class AuthService(
    IUserRepository users,
    ITokenRepository tokens,
    IPasswordHasher hasher,
    IJwtTokenService jwt,
    TimeProvider clock) : IAuthService
{
    private const string InvalidCredentials = "Invalid email or password.";

    public async Task<UserProfileDto> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var email = NormalizeEmail(request.Email);
        if (!request.Password.Any(char.IsLetter) || !request.Password.Any(char.IsDigit))
        {
            throw new BusinessRuleException("Password must contain at least one letter and one digit.");
        }

        if (await users.EmailExistsAsync(email, ct))
        {
            throw new ConflictException("User with this email already exists.");
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            FullName = request.FullName.Trim(),
            Role = UserRole.Student, // роль ніколи не береться із запиту
            PasswordHash = hasher.Hash(request.Password),
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        await users.AddAsync(user, ct);
        await users.SaveChangesAsync(ct);
        return ToProfile(user);
    }

    public async Task<TokenResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var user = await users.GetByEmailAsync(NormalizeEmail(request.Email), ct);
        // Однакова відповідь і однаковий час для «немає такого email» і «невірний пароль».
        var ok = hasher.Verify(request.Password, user?.PasswordHash);
        if (user is null || !ok)
        {
            throw new UnauthorizedException(InvalidCredentials);
        }

        return await IssueAsync(user, familyId: Guid.NewGuid(), ct);
    }

    public async Task<TokenResponse> RefreshAsync(RefreshRequest request, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var stored = await tokens.GetRefreshByHashAsync(HashToken(request.RefreshToken), ct)
            ?? throw new UnauthorizedException("Invalid refresh token.");

        if (stored.RevokedAt is not null)
        {
            // Повторне використання вже обміняного токена — ознака викрадення:
            // відкликаємо всю «сім'ю», користувач має увійти заново.
            if (stored.ReplacedByTokenId is not null)
            {
                foreach (var t in await tokens.GetActiveFamilyAsync(stored.FamilyId, ct))
                {
                    Revoke(t, now, "reuse-detected");
                }

                await tokens.SaveChangesAsync(ct);
            }

            throw new UnauthorizedException("Refresh token has been revoked.");
        }

        if (stored.ExpiresAt <= now)
        {
            throw new UnauthorizedException("Refresh token has expired.");
        }

        var user = await users.GetByIdAsync(stored.UserId, ct)
            ?? throw new UnauthorizedException("User no longer exists.");

        // Ротація: старий токен відкликається, видається новий у тій самій сім'ї.
        var response = await IssueAsync(user, stored.FamilyId, ct, replaced: stored);
        return response;
    }

    public async Task LogoutAsync(Guid userId, string accessJti, DateTime accessExpiresAt, string? refreshToken, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;

        // 1) access token стає недійсним одразу, не чекаючи закінчення 15 хвилин;
        await tokens.AddRevokedAccessAsync(new RevokedAccessToken { Jti = accessJti, ExpiresAt = accessExpiresAt }, ct);

        // 2) refresh token (якщо передано і він належить цьому користувачу) — відкликається разом із сім'єю.
        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var stored = await tokens.GetRefreshByHashAsync(HashToken(refreshToken), ct);
            if (stored is not null && stored.UserId == userId)
            {
                foreach (var t in await tokens.GetActiveFamilyAsync(stored.FamilyId, ct))
                {
                    Revoke(t, now, "logout");
                }
            }
        }

        await tokens.SaveChangesAsync(ct);
    }

    public async Task<Guid> ResolveExternalUserAsync(ExternalIdentity identity, CancellationToken ct = default)
    {
        // 1) Уже входив через цей провайдер — шукаємо за незмінним id у провайдера.
        var linked = await users.GetByExternalLoginAsync(identity.Provider, identity.ProviderKey, ct);
        if (linked is not null)
        {
            await users.SaveChangesAsync(ct);
            return linked.Id;
        }

        // Без підтвердженого email не можна ні прив'язати існуючий акаунт, ні створити новий:
        // інакше хтось міг би вказати у провайдера чужу адресу і заволодіти обліковим записом.
        if (string.IsNullOrWhiteSpace(identity.Email) || !identity.EmailVerified)
        {
            throw new BusinessRuleException($"{identity.Provider} did not return a verified email address.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var email = NormalizeEmail(identity.Email);

        // 2) Є локальний акаунт з тим самим підтвердженим email — прив'язуємо провайдера до нього.
        //    Роль не змінюється: зовнішній вхід ніколи не підвищує права.
        var user = await users.GetByEmailAsync(email, ct);
        if (user is null)
        {
            // 3) Новий користувач — завжди Student і без пароля.
            user = new User
            {
                Id = Guid.NewGuid(),
                Email = email,
                FullName = string.IsNullOrWhiteSpace(identity.DisplayName) ? email : identity.DisplayName.Trim(),
                Role = UserRole.Student,
                PasswordHash = null,
                CreatedAt = now,
            };
            await users.AddAsync(user, ct);
        }

        await users.AddExternalLoginAsync(
            new ExternalLogin
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                Provider = identity.Provider,
                ProviderKey = identity.ProviderKey,
                DisplayName = identity.DisplayName,
                CreatedAt = now,
                LastUsedAt = now,
            },
            ct);
        await users.SaveChangesAsync(ct);
        return user.Id;
    }

    public async Task<TokenResponse> IssueForUserAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.GetByIdAsync(userId, ct) ?? throw new UnauthorizedException("User no longer exists.");
        return await IssueAsync(user, familyId: Guid.NewGuid(), ct);
    }

    public async Task<UserProfileDto> GetProfileAsync(Guid userId, CancellationToken ct = default) =>
        ToProfile(await users.GetByIdAsync(userId, ct) ?? throw NotFoundException.For("User", userId));

    private async Task<TokenResponse> IssueAsync(User user, Guid familyId, CancellationToken ct, RefreshToken? replaced = null)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var access = jwt.CreateAccessToken(user);

        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var refresh = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            FamilyId = familyId,
            TokenHash = HashToken(raw),
            CreatedAt = now,
            ExpiresAt = now.AddDays(jwt.RefreshTokenLifetimeDays),
        };
        await tokens.AddRefreshAsync(refresh, ct);

        if (replaced is not null)
        {
            Revoke(replaced, now, "rotated");
            replaced.ReplacedByTokenId = refresh.Id;
        }

        await tokens.SaveChangesAsync(ct);
        return new TokenResponse(access.Token, "Bearer", jwt.AccessTokenLifetimeSeconds, raw, refresh.ExpiresAt);
    }

    private static void Revoke(RefreshToken token, DateTime now, string reason)
    {
        token.RevokedAt ??= now;
        token.RevokedReason ??= reason;
    }

    public static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static UserProfileDto ToProfile(User u) => new(u.Id, u.Email, u.FullName, u.Role.ToString(), u.CreatedAt);
}
