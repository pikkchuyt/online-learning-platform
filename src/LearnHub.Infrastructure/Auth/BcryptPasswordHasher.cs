using LearnHub.Application.Auth;

namespace LearnHub.Infrastructure.Auth;

/// <summary>bcrypt з work factor 12 і випадковою сіллю (сіль зберігається всередині хеша).</summary>
public sealed class BcryptPasswordHasher : IPasswordHasher
{
    private const int WorkFactor = 12;
    private static readonly Lazy<string> DummyHash = new(() => BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString(), WorkFactor));

    public string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);

    public bool Verify(string password, string? hash)
    {
        if (hash is null)
        {
            _ = BCrypt.Net.BCrypt.Verify(password, DummyHash.Value);
            return false;
        }

        return BCrypt.Net.BCrypt.Verify(password, hash);
    }
}
