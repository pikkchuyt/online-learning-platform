namespace LearnHub.Domain.Entities;

/// <summary>
/// Прив'язка облікового запису до зовнішнього провайдера (OAuth).
/// Користувача ідентифікує пара (Provider, ProviderKey): незмінний id у провайдера, а не email,
/// бо email у провайдера можна змінити.
/// </summary>
public class ExternalLogin
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }

    /// <summary>Назва провайдера, наприклад "GitHub".</summary>
    public string Provider { get; set; } = string.Empty;

    /// <summary>Незмінний ідентифікатор користувача у провайдера.</summary>
    public string ProviderKey { get; set; } = string.Empty;

    /// <summary>Логін / ім'я у провайдера (для відображення).</summary>
    public string? DisplayName { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime LastUsedAt { get; set; }
}
