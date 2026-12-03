using System.Net;
using System.Net.Http.Json;

using LearnHub.Application.Auth;
using LearnHub.Application.Courses;
using LearnHub.Application.Users;
using LearnHub.Domain.Common;
using LearnHub.Domain.Enums;
using LearnHub.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Tests;

[Collection(ApiCollection.Name)]
public sealed class SecurityTests(LearnHubApiFactory factory)
{
    [Fact]
    public async Task AdminEndpoint_Distinguishes401And403()
    {
        var anonymous = await factory.CreateClient().GetAsync("/api/admin/users");
        var teacher = await (await factory.CreateClientAsAsync(UserRole.Teacher)).GetAsync("/api/admin/users");
        var admin = await (await factory.CreateClientAsAsync(UserRole.Admin)).GetAsync("/api/admin/users");

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, teacher.StatusCode);
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
        Assert.Equal("application/problem+json", teacher.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task ChangeRole_PromotesStudent_AndRevokesRefreshTokens()
    {
        var client = factory.CreateClient();
        var email = $"promote-{Guid.NewGuid():N}@test.local";
        (await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "Str0ngPassword", "Future Teacher"))).EnsureSuccessStatusCode();
        var tokens = await (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Str0ngPassword")))
            .Content.ReadFromJsonAsync<TokenResponse>();
        var userId = await factory.WithDbAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
        var admin = await factory.CreateClientAsAsync(UserRole.Admin);

        var response = await admin.PutAsJsonAsync($"/api/admin/users/{userId}/role", new ChangeRoleRequest(UserRole.Teacher));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(UserRole.Teacher, await factory.WithDbAsync(db => db.Users.Where(u => u.Id == userId).Select(u => u.Role).SingleAsync()));
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(tokens!.RefreshToken))).StatusCode);

        // новий вхід → токен уже з роллю Teacher → може створити курс
        var fresh = await (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, "Str0ngPassword")))
            .Content.ReadFromJsonAsync<TokenResponse>();
        var asTeacher = factory.CreateClient();
        asTeacher.DefaultRequestHeaders.Authorization = new("Bearer", fresh!.AccessToken);
        Assert.Equal(HttpStatusCode.Created,
            (await asTeacher.PostAsJsonAsync("/api/courses", new CreateCourseRequest("Promoted teacher course", null, "testing"))).StatusCode);
    }

    [Fact]
    public async Task Cors_Preflight_AllowsConfiguredOrigin_Only()
    {
        var client = factory.CreateClient();

        var allowed = await client.SendAsync(Preflight("http://localhost:5173"));
        var denied = await client.SendAsync(Preflight("https://evil.example"));

        Assert.Equal("http://localhost:5173", allowed.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.False(denied.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Responses_HaveSecurityHeaders()
    {
        var response = await factory.CreateClient().GetAsync("/api/courses");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("' OR 1=1 --")]
    [InlineData("'; DROP TABLE courses; --")]
    [InlineData("%")]
    [InlineData("_")]
    public async Task Search_TreatsInputAsData_NotSqlOrWildcard(string payload)
    {
        await factory.WithDbAsync(async db => await db.CourseAsync((await db.UserAsync(UserRole.Teacher)).Id));
        var total = await factory.WithDbAsync(db => db.Courses.CountAsync(c => c.IsPublished));

        var page = await factory.CreateClient().GetFromJsonAsync<PagedResult<CourseListItemDto>>(
            $"/api/courses?search={Uri.EscapeDataString(payload)}");

        Assert.Equal(0, page!.TotalCount); // жодна назва не містить цього тексту буквально
        Assert.Equal(total, await factory.WithDbAsync(db => db.Courses.CountAsync(c => c.IsPublished))); // таблиця ціла
    }

    private static HttpRequestMessage Preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/courses");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        return request;
    }

    [Fact]
    public async Task Login_IsRateLimited_WithRetryAfterAndProblemDetails()
    {
        await using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:AuthPermitPerMinute", "3"));
        var client = limited.CreateClient();
        var attempt = new LoginRequest("nobody@test.local", "WrongPassword1");

        for (var i = 0; i < 3; i++)
        {
            var allowed = await client.PostAsJsonAsync("/api/auth/login", attempt);
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        var rejected = await client.PostAsJsonAsync("/api/auth/login", attempt);

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.True(rejected.Headers.RetryAfter?.Delta > TimeSpan.Zero);
        Assert.Equal("application/problem+json", rejected.Content.Headers.ContentType?.MediaType);
    }
}
