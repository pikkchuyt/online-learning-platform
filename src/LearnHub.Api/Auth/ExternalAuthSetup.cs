using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;

using LearnHub.Api.Extensions;

using Microsoft.AspNetCore.Authentication.OAuth;

namespace LearnHub.Api.Auth;

/// <summary>
/// Налаштування OAuth-провайдера GitHub. ClientId/ClientSecret — лише з user-secrets або змінних оточення.
/// Адреси endpoint-ів можна перевизначити (локальна заглушка для демо й тестів).
/// </summary>
public sealed class GitHubAuthSettings
{
    public const string SectionName = "Authentication:GitHub";

    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string AuthorizationEndpoint { get; set; } = "https://github.com/login/oauth/authorize";
    public string TokenEndpoint { get; set; } = "https://github.com/login/oauth/access_token";
    public string UserInformationEndpoint { get; set; } = "https://api.github.com/user";
    public string UserEmailsEndpoint { get; set; } = "https://api.github.com/user/emails";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}

public static class ExternalAuthSetup
{
    /// <summary>Тимчасова cookie, у якій живе результат OAuth між callback-ом провайдера і видачею нашого JWT.</summary>
    public const string ExternalScheme = "External";
    public const string GitHubScheme = "GitHub";
    public const string EmailVerifiedClaim = "email_verified";
    public const string ReturnUrlItem = "returnUrl";

    public static IServiceCollection AddExternalAuthentication(this IServiceCollection services, IConfiguration config)
    {
        var github = config.GetSection(GitHubAuthSettings.SectionName).Get<GitHubAuthSettings>() ?? new GitHubAuthSettings();

        var auth = services.AddAuthentication()
            .AddCookie(ExternalScheme, o =>
            {
                o.Cookie.Name = "learnhub.external";
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                o.ExpireTimeSpan = TimeSpan.FromMinutes(5);
                o.SlidingExpiration = false;
            });

        // Провайдер реєструється лише тоді, коли є ClientId і ClientSecret — без секретів у коді чи appsettings.
        if (github.IsConfigured)
        {
            auth.AddOAuth(GitHubScheme, "GitHub", o => ConfigureGitHub(o, github));
        }

        services.AddDistributedMemoryCache(); // для одноразових кодів обміну; у кластері — Redis (IDistributedCache)
        return services;
    }

    private static void ConfigureGitHub(OAuthOptions o, GitHubAuthSettings s)
    {
        o.SignInScheme = ExternalScheme;
        o.ClientId = s.ClientId;
        o.ClientSecret = s.ClientSecret;
        o.AuthorizationEndpoint = s.AuthorizationEndpoint;
        o.TokenEndpoint = s.TokenEndpoint;
        o.UserInformationEndpoint = s.UserInformationEndpoint;
        o.CallbackPath = "/api/auth/external/github/callback";
        o.UsePkce = true;      // authorization code flow + PKCE (S256)
        o.SaveTokens = false;  // токен GitHub нам потрібен лише один раз — не зберігаємо
        o.Scope.Add("read:user");
        o.Scope.Add("user:email");

        // Cookie кореляції (захист state від CSRF) — Lax, бо повертаємося з GitHub звичайним GET-переходом.
        o.CorrelationCookie.SameSite = SameSiteMode.Lax;
        o.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;

        o.Events = new OAuthEvents
        {
            OnCreatingTicket = async context =>
            {
                var ct = context.HttpContext.RequestAborted;
                using var user = await GetJsonAsync(context, s.UserInformationEndpoint, ct);
                var root = user.RootElement;

                context.Identity!.AddClaim(new Claim(ClaimTypes.NameIdentifier, root.GetProperty("id").GetRawText()));
                var login = root.TryGetProperty("login", out var l) ? l.GetString() : null;
                var name = root.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : login;
                if (!string.IsNullOrWhiteSpace(name))
                {
                    context.Identity.AddClaim(new Claim(ClaimTypes.Name, name));
                }

                // Email у профілі GitHub може бути прихованим або непідтвердженим,
                // тому беремо основну ПІДТВЕРДЖЕНУ адресу з /user/emails.
                using var emails = await GetJsonAsync(context, s.UserEmailsEndpoint, ct);
                foreach (var e in emails.RootElement.EnumerateArray())
                {
                    if (e.TryGetProperty("primary", out var p) && p.GetBoolean()
                        && e.TryGetProperty("verified", out var v) && v.GetBoolean())
                    {
                        context.Identity.AddClaim(new Claim(ClaimTypes.Email, e.GetProperty("email").GetString()!));
                        context.Identity.AddClaim(new Claim(EmailVerifiedClaim, "true"));
                        break;
                    }
                }
            },

            // Користувач натиснув «Cancel» у GitHub або state не збігся — повертаємо його на фронтенд з кодом помилки,
            // без деталей винятку.
            OnRemoteFailure = async context =>
            {
                context.HandleResponse();
                var returnUrl = context.Properties?.Items.TryGetValue(ReturnUrlItem, out var r) == true ? r : null;
                if (returnUrl is not null)
                {
                    context.Response.Redirect(QueryAppend(returnUrl, "error", "external_login_failed"));
                    return;
                }

                // Підроблений / прострочений state: немає куди повертати — 400 без деталей винятку.
                await Results.Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "External login failed",
                    type: "https://tools.ietf.org/html/rfc9110#section-15.5.1",
                    detail: "The login request is invalid or has expired. Start the login again.")
                    .ExecuteAsync(context.HttpContext);
            },
        };
    }

    private static async Task<JsonDocument> GetJsonAsync(OAuthCreatingTicketContext context, string url, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AccessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("LearnHub", "1.0"));

        using var response = await context.Backchannel.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
    }

    public static string QueryAppend(string url, string key, string value) =>
        url + (url.Contains('?', StringComparison.Ordinal) ? "&" : "?") + key + "=" + Uri.EscapeDataString(value);

    /// <summary>
    /// Захист від open redirect: повертати користувача можна лише на origin-и фронтенду з налаштувань CORS.
    /// </summary>
    public static bool IsAllowedReturnUrl(string? returnUrl, CorsSettings cors) =>
        Uri.TryCreate(returnUrl, UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https"
        && string.IsNullOrEmpty(uri.UserInfo)
        && cors.AllowedOrigins.Any(o => string.Equals(o.TrimEnd('/'), uri.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase));
}
