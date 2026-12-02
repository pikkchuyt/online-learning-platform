using LearnHub.Domain.Entities;

namespace LearnHub.Application.Auth;

public interface IPasswordHasher
{
    string Hash(string password);
    /// <summary>
    /// Перевіряє пароль. Якщо hash = null (користувача немає), все одно виконує
    /// дорогу перевірку з фіктивним хешем і повертає false — час відповіді однаковий.
    /// </summary>
    bool Verify(string password, string? hash);
}

public interface IJwtTokenService
{
    AccessToken CreateAccessToken(User user);
    int AccessTokenLifetimeSeconds { get; }
    int RefreshTokenLifetimeDays { get; }
}
