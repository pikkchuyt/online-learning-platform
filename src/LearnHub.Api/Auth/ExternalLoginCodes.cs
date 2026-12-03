using System.Security.Cryptography;
using System.Text;

using Microsoft.Extensions.Caching.Distributed;

namespace LearnHub.Api.Auth;

/// <summary>
/// Одноразові коди обміну: після входу через провайдера фронтенд отримує не JWT в URL,
/// а короткий випадковий код (60 с, одне використання), який обмінює на токени POST-запитом.
/// У кеші зберігається лише SHA-256 від коду.
/// </summary>
public sealed class ExternalLoginCodes(IDistributedCache cache)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);
    private static readonly SemaphoreSlim RedeemLock = new(1, 1);

    public async Task<string> CreateAsync(Guid userId, CancellationToken ct)
    {
        var code = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        await cache.SetStringAsync(Key(code), userId.ToString(), new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = Lifetime }, ct);
        return code;
    }

    public async Task<Guid?> RedeemAsync(string code, CancellationToken ct)
    {
        var key = Key(code);

        // «Прочитати й видалити» під блокуванням, щоб два паралельні запити не обміняли один код двічі.
        // (Для кількох інстансів із Redis тут був би атомарний GETDEL.)
        await RedeemLock.WaitAsync(ct);
        try
        {
            var value = await cache.GetStringAsync(key, ct);
            if (value is null)
            {
                return null;
            }

            await cache.RemoveAsync(key, ct);
            return Guid.Parse(value);
        }
        finally
        {
            RedeemLock.Release();
        }
    }

    private static string Key(string code) =>
        "ext-code:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
}
