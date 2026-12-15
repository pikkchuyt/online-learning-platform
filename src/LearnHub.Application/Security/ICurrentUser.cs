using LearnHub.Domain.Enums;

namespace LearnHub.Application.Security;

/// <summary>Хто виконує запит (з перевіреного JWT). Реалізація — в Api через HttpContext.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>Id користувача; для анонімного запиту — Guid.Empty.</summary>
    Guid Id { get; }

    UserRole? Role { get; }

    bool IsAdmin => Role == UserRole.Admin;
}
