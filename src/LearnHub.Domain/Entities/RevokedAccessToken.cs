namespace LearnHub.Domain.Entities;

/// <summary>Відкликаний access token (за jti) — діє до закінчення строку токена.</summary>
public class RevokedAccessToken
{
    public string Jti { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}
