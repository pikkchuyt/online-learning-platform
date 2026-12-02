using System.ComponentModel.DataAnnotations;

namespace LearnHub.Application.Auth;

public sealed record RegisterRequest(
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(72, MinimumLength = 8)] string Password,
    [Required, StringLength(200, MinimumLength = 2)] string FullName);

public sealed record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public sealed record RefreshRequest([Required] string RefreshToken);

public sealed record LogoutRequest(string? RefreshToken);

/// <summary>Пара токенів: короткий access (JWT) і довгий refresh (непрозорий рядок).</summary>
public sealed record TokenResponse(
    string AccessToken,
    string TokenType,
    int ExpiresIn,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt);

public sealed record UserProfileDto(Guid Id, string Email, string FullName, string Role, DateTime CreatedAt);

public sealed record AccessToken(string Token, string Jti, DateTime ExpiresAt);
