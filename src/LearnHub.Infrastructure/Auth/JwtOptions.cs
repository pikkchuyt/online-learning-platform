namespace LearnHub.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "learnhub";
    public string Audience { get; set; } = "learnhub-api";

    /// <summary>Секрет HMAC-SHA256 (≥ 32 байти). Лише з user-secrets / змінних оточення.</summary>
    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
}
