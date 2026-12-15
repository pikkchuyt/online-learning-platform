using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace LearnHub.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>Id користувача з claim "sub" перевіреного токена.</summary>
    public static Guid GetUserId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)
            ? id
            : throw new InvalidOperationException("Authenticated principal has no valid 'sub' claim.");

    public static string GetJti(this ClaimsPrincipal user) =>
        user.FindFirstValue(JwtRegisteredClaimNames.Jti) ?? string.Empty;

    public static DateTime GetTokenExpiry(this ClaimsPrincipal user) =>
        long.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Exp), out var exp)
            ? DateTimeOffset.FromUnixTimeSeconds(exp).UtcDateTime
            : DateTime.UtcNow.AddHours(1);
}
