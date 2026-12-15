namespace LearnHub.Domain.Entities;

/// <summary>
/// Токен оновлення. У БД зберігається лише SHA-256 хеш — витік таблиці не дає робочих токенів.
/// Токени одного входу утворюють «сім'ю» (FamilyId) для виявлення повторного використання.
/// </summary>
public class RefreshToken
{
    public Guid Id { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public Guid FamilyId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? RevokedReason { get; set; }
    public Guid? ReplacedByTokenId { get; set; }

    public Guid UserId { get; set; }
    public User? User { get; set; }

    public bool IsActive(DateTime now) => RevokedAt is null && ExpiresAt > now;
}
