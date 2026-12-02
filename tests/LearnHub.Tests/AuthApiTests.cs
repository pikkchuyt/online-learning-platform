using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using LearnHub.Application.Auth;
using LearnHub.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Tests;

[Collection(ApiCollection.Name)]
public sealed class AuthApiTests(LearnHubApiFactory factory)
{
    private const string Password = "Str0ngPassword";
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Register_StoresBcryptHash_NotPlainPassword()
    {
        var email = NewEmail();

        var response = await _client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, Password, "Test Student"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var hash = await factory.WithDbAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.PasswordHash).SingleAsync());
        Assert.StartsWith("$2", hash, StringComparison.Ordinal);
        Assert.DoesNotContain(Password, hash!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_WithWrongPassword_AndUnknownEmail_ReturnSame401()
    {
        var email = await RegisterAsync();

        var wrong = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Wrong-pass-1"));
        var unknown = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(NewEmail(), "Wrong-pass-1"));

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(await Detail(wrong), await Detail(unknown));
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutToken_Returns401_WithToken_Returns200()
    {
        var tokens = await LoginAsync(await RegisterAsync());

        var anonymous = await _client.GetAsync("/api/auth/me");
        var authorized = await Send(HttpMethod.Get, "/api/auth/me", tokens.AccessToken);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.OK, authorized.StatusCode);
    }

    [Fact]
    public async Task TamperedToken_Returns401()
    {
        var tokens = await LoginAsync(await RegisterAsync());
        var parts = tokens.AccessToken.Split('.');
        var tampered = $"{parts[0]}.{parts[1]}x.{parts[2]}";

        var response = await Send(HttpMethod.Get, "/api/auth/me", tampered);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task FullCycle_Login_Refresh_Logout()
    {
        var email = await RegisterAsync();
        var first = await LoginAsync(email);

        // оновлення: нова пара, старий refresh більше не працює
        var refreshed = await (await _client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken)))
            .Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotEqual(first.RefreshToken, refreshed!.RefreshToken);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, "/api/auth/me", refreshed.AccessToken)).StatusCode);

        // вихід: і access, і refresh відкликано
        var logout = await Send(HttpMethod.Post, "/api/auth/logout", refreshed.AccessToken, new LogoutRequest(refreshed.RefreshToken));
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(HttpMethod.Get, "/api/auth/me", refreshed.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(refreshed.RefreshToken))).StatusCode);
    }

    [Fact]
    public async Task ReusingRotatedRefreshToken_RevokesWholeSession()
    {
        var first = await LoginAsync(await RegisterAsync());
        var second = await (await _client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken)))
            .Content.ReadFromJsonAsync<TokenResponse>();

        var reuse = await _client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken));
        var afterReuse = await _client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(second!.RefreshToken));

        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
    }

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@test.local";

    private async Task<string> RegisterAsync()
    {
        var email = NewEmail();
        (await _client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, Password, "Test User"))).EnsureSuccessStatusCode();
        return email;
    }

    private async Task<TokenResponse> LoginAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, Password));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TokenResponse>())!;
    }

    private Task<HttpResponseMessage> Send(HttpMethod method, string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return _client.SendAsync(request);
    }

    private static async Task<string?> Detail(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>())?.Detail;
}
