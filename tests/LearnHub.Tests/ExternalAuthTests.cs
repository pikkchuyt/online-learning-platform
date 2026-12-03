using System.Net;
using System.Net.Http.Json;
using System.Web;

using LearnHub.Application.Auth;
using LearnHub.Domain.Enums;
using LearnHub.Tests.Infrastructure;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace LearnHub.Tests;

/// <summary>
/// Повний authorization code flow через справжній OAuth-обробник ASP.NET Core;
/// підмінено лише мережеві виклики до GitHub (FakeGitHub).
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ExternalAuthTests(LearnHubApiFactory factory)
{
    private const string ReturnUrl = "http://localhost:5173/auth/callback";

    [Fact]
    public async Task Challenge_RedirectsToGitHub_WithStateAndPkce()
    {
        var client = Browser();

        var response = await client.GetAsync($"/api/auth/external/github?returnUrl={Uri.EscapeDataString(ReturnUrl)}");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.StartsWith("https://github.test/login/oauth/authorize", location.ToString(), StringComparison.Ordinal);
        var q = HttpUtility.ParseQueryString(location.Query);
        Assert.Equal(FakeGitHub.ClientId, q["client_id"]);
        Assert.Equal("code", q["response_type"]);
        Assert.Equal("S256", q["code_challenge_method"]);
        Assert.False(string.IsNullOrEmpty(q["code_challenge"]));
        Assert.False(string.IsNullOrEmpty(q["state"]));
        Assert.Null(q["client_secret"]); // секрет ніколи не потрапляє в браузер
    }

    [Theory]
    [InlineData("https://evil.example/steal")]
    [InlineData("//evil.example")]
    [InlineData("javascript:alert(1)")]
    [InlineData("")]
    public async Task Challenge_RejectsForeignReturnUrl(string returnUrl)
    {
        var response = await Browser().GetAsync($"/api/auth/external/github?returnUrl={Uri.EscapeDataString(returnUrl)}");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UnknownProvider_Returns404()
    {
        var response = await Browser().GetAsync($"/api/auth/external/facebook?returnUrl={Uri.EscapeDataString(ReturnUrl)}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task FullFlow_CreatesStudent_AndIssuesTokens()
    {
        factory.GitHub.UserId = Random.Shared.NextInt64(1_000_000, 9_000_000);
        factory.GitHub.Email = $"gh-{Guid.NewGuid():N}@example.com";
        factory.GitHub.EmailVerified = true;

        var tokens = await LoginWithGitHubAsync();

        var me = factory.CreateClient();
        me.DefaultRequestHeaders.Authorization = new("Bearer", tokens.AccessToken);
        var profile = await me.GetFromJsonAsync<UserProfileDto>("/api/auth/me");
        Assert.Equal(factory.GitHub.Email, profile!.Email);
        Assert.Equal("Student", profile.Role);

        // Обмін code у GitHub відбувся з client_secret і PKCE verifier.
        Assert.Equal(FakeGitHub.ClientSecret, factory.GitHub.LastTokenRequest!["client_secret"]);
        Assert.True(factory.GitHub.LastTokenRequest.ContainsKey("code_verifier"));

        // Створений користувач не має пароля — увійти за паролем неможливо.
        var hash = await factory.WithDbAsync(db => db.Users.Where(u => u.Id == profile.Id).Select(u => u.PasswordHash).SingleAsync());
        Assert.Null(hash);

        // Повторний вхід тим самим акаунтом GitHub — той самий користувач, без дублікатів.
        var again = await LoginWithGitHubAsync();
        me.DefaultRequestHeaders.Authorization = new("Bearer", again.AccessToken);
        Assert.Equal(profile.Id, (await me.GetFromJsonAsync<UserProfileDto>("/api/auth/me"))!.Id);
        Assert.Equal(1, await factory.WithDbAsync(db => db.ExternalLogins.CountAsync(l => l.UserId == profile.Id)));
    }

    [Fact]
    public async Task ExistingUserWithSameVerifiedEmail_IsLinked_AndKeepsRole()
    {
        var (teacher, _) = await factory.CreateUserClientAsync(UserRole.Teacher);
        factory.GitHub.UserId = Random.Shared.NextInt64(1_000_000, 9_000_000);
        factory.GitHub.Email = teacher.Email.ToUpperInvariant();
        factory.GitHub.EmailVerified = true;

        var tokens = await LoginWithGitHubAsync();

        var me = factory.CreateClient();
        me.DefaultRequestHeaders.Authorization = new("Bearer", tokens.AccessToken);
        var profile = await me.GetFromJsonAsync<UserProfileDto>("/api/auth/me");
        Assert.Equal(teacher.Id, profile!.Id);
        Assert.Equal("Teacher", profile.Role);
    }

    [Fact]
    public async Task UnverifiedEmail_IsRejected_AndNoUserCreated()
    {
        var email = $"unverified-{Guid.NewGuid():N}@example.com";
        factory.GitHub.UserId = Random.Shared.NextInt64(1_000_000, 9_000_000);
        factory.GitHub.Email = email;
        factory.GitHub.EmailVerified = false;

        var final = await RunFlowAsync();

        Assert.Equal("email_not_verified", HttpUtility.ParseQueryString(final.Query)["error"]);
        Assert.False(await factory.WithDbAsync(db => db.Users.AnyAsync(u => u.Email == email)));
    }

    [Fact]
    public async Task WrongState_IsRejected()
    {
        var client = Browser();
        await client.GetAsync($"/api/auth/external/github?returnUrl={Uri.EscapeDataString(ReturnUrl)}");

        var callback = await client.GetAsync($"/api/auth/external/github/callback?code={FakeGitHub.ValidCode}&state=forged");

        Assert.Equal(HttpStatusCode.BadRequest, callback.StatusCode);
        Assert.Equal("application/problem+json", callback.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task ExchangeCode_IsSingleUse()
    {
        factory.GitHub.UserId = Random.Shared.NextInt64(1_000_000, 9_000_000);
        factory.GitHub.Email = $"once-{Guid.NewGuid():N}@example.com";
        factory.GitHub.EmailVerified = true;
        var final = await RunFlowAsync();
        var code = HttpUtility.ParseQueryString(final.Query)["code"]!;
        var api = factory.CreateClient();

        var first = await api.PostAsJsonAsync("/api/auth/external/exchange", new ExternalExchangeRequest(code));
        var second = await api.PostAsJsonAsync("/api/auth/external/exchange", new ExternalExchangeRequest(code));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
    }

    [Fact]
    public async Task Providers_ListsGitHub()
    {
        var providers = await factory.CreateClient().GetFromJsonAsync<string[]>("/api/auth/external/providers");
        Assert.Contains("github", providers!);
    }

    private HttpClient Browser() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    /// <summary>Проходить шлях браузера: LearnHub → GitHub → callback → complete. Повертає фінальну адресу фронтенду.</summary>
    private async Task<Uri> RunFlowAsync()
    {
        var browser = Browser();

        var toGitHub = await browser.GetAsync($"/api/auth/external/github?returnUrl={Uri.EscapeDataString(ReturnUrl)}");
        var q = HttpUtility.ParseQueryString(toGitHub.Headers.Location!.Query);
        factory.GitHub.ExpectedCodeChallenge = q["code_challenge"];

        // «Користувач натиснув Authorize» — GitHub повертає браузер на наш callback з code і тим самим state.
        var callback = await browser.GetAsync($"/api/auth/external/github/callback?code={FakeGitHub.ValidCode}&state={Uri.EscapeDataString(q["state"]!)}");
        Assert.Equal(HttpStatusCode.Found, callback.StatusCode);

        var complete = await browser.GetAsync(callback.Headers.Location);
        Assert.Equal(HttpStatusCode.Found, complete.StatusCode);
        var final = complete.Headers.Location!;
        Assert.StartsWith(ReturnUrl, final.ToString(), StringComparison.Ordinal);
        return final;
    }

    private async Task<TokenResponse> LoginWithGitHubAsync()
    {
        var final = await RunFlowAsync();
        var code = HttpUtility.ParseQueryString(final.Query)["code"];
        Assert.False(string.IsNullOrEmpty(code));

        var exchange = await factory.CreateClient().PostAsJsonAsync("/api/auth/external/exchange", new ExternalExchangeRequest(code!));
        exchange.EnsureSuccessStatusCode();
        return (await exchange.Content.ReadFromJsonAsync<TokenResponse>())!;
    }
}
