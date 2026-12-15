using System.Net;
using System.Net.Http.Json;
using System.Text;

using LearnHub.Domain.Enums;
using LearnHub.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace LearnHub.Tests;

[Collection(ApiCollection.Name)]
public sealed class InputValidationTests(LearnHubApiFactory factory)
{
    [Fact]
    public async Task Register_WithRoleField_IsRejected_NotEscalated()
    {
        var email = $"mass-{Guid.NewGuid():N}@test.local";

        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/register",
            new { email, password = "Str0ngPassword", fullName = "Mass Assign", role = "Admin" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(await factory.WithDbAsync(db => db.Users.AnyAsync(u => u.Email == email)));
    }

    [Fact]
    public async Task CreateCourse_WithForeignTeacherId_IsRejected()
    {
        var (otherTeacher, _) = await factory.CreateUserClientAsync(UserRole.Teacher);
        var client = await factory.CreateClientAsAsync(UserRole.Teacher);

        var response = await client.PostAsJsonAsync("/api/courses",
            new { title = "Mass assignment", description = "x", category = "it", teacherId = otherTeacher.Id, isPublished = true });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(await factory.WithDbAsync(db => db.Courses.AnyAsync(c => c.Title == "Mass assignment")));
    }

    [Fact]
    public async Task MalformedJson_Returns400_WithoutInternalDetails()
    {
        var client = await factory.CreateClientAsAsync(UserRole.Teacher);
        using var body = new StringContent("{\"title\": {\"$type\": \"System.IO.File\"}, \"description\": 1}", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/courses", body);
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("System.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Exception", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OversizedJsonBody_Returns413()
    {
        var client = await factory.CreateClientAsAsync(UserRole.Teacher);
        var huge = new string('a', 300 * 1024);
        using var body = new StringContent($"{{\"title\":\"Big\",\"description\":\"{huge}\",\"category\":\"it\"}}", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/courses", body);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task DeeplyNestedJson_IsRejected()
    {
        var client = await factory.CreateClientAsAsync(UserRole.Teacher);
        var nested = string.Concat(Enumerable.Repeat("{\"a\":", 100)) + "1" + new string('}', 100);
        using var body = new StringContent($"{{\"title\":{nested}}}", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/courses", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
