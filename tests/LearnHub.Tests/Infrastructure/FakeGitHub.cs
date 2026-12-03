using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LearnHub.Tests.Infrastructure;

/// <summary>
/// Підміняє мережеві виклики OAuth-обробника до GitHub (обмін code на токен, /user, /user/emails).
/// Перевіряє те, що перевірив би справжній GitHub: client_secret, code і PKCE code_verifier.
/// </summary>
public sealed class FakeGitHub : HttpMessageHandler
{
    public const string ClientId = "test-client-id";
    public const string ClientSecret = "test-client-secret";
    public const string ValidCode = "valid-github-code";

    public long UserId { get; set; } = 1001;
    public string Login { get; set; } = "octo-student";
    public string? Email { get; set; } = "octo@example.com";
    public bool EmailVerified { get; set; } = true;

    /// <summary>code_challenge з останнього редиректу на GitHub — тест передає його сюди.</summary>
    public string? ExpectedCodeChallenge { get; set; }

    public Dictionary<string, string>? LastTokenRequest { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (request.Method == HttpMethod.Post && path.EndsWith("/access_token", StringComparison.Ordinal))
        {
            var form = (await request.Content!.ReadAsStringAsync(cancellationToken))
                .Split('&').Select(p => p.Split('=', 2))
                .ToDictionary(p => Uri.UnescapeDataString(p[0]), p => Uri.UnescapeDataString(p[1].Replace('+', ' ')));
            LastTokenRequest = form;

            var verifierOk = ExpectedCodeChallenge is not null
                && form.TryGetValue("code_verifier", out var verifier)
                && Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))) == ExpectedCodeChallenge;

            if (form.GetValueOrDefault("client_id") != ClientId || form.GetValueOrDefault("client_secret") != ClientSecret
                || form.GetValueOrDefault("code") != ValidCode || !verifierOk)
            {
                return Json(HttpStatusCode.BadRequest, new { error = "bad_verification_code" });
            }

            return Json(HttpStatusCode.OK, new { access_token = "gho_fake_token", token_type = "bearer", scope = "read:user,user:email" });
        }

        if (request.Headers.Authorization?.Parameter != "gho_fake_token")
        {
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        }

        if (path.EndsWith("/user/emails", StringComparison.Ordinal))
        {
            object[] emails = Email is null
                ? []
                : [new { email = Email, primary = true, verified = EmailVerified }, new { email = "other@example.com", primary = false, verified = true }];
            return Json(HttpStatusCode.OK, emails);
        }

        if (path.EndsWith("/user", StringComparison.Ordinal))
        {
            return Json(HttpStatusCode.OK, new { id = UserId, login = Login, name = "Octo Student", email = (string?)null });
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    private static HttpResponseMessage Json(HttpStatusCode status, object body) =>
        new(status) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
