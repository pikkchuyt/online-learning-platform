using System.Net;
using System.Net.Http.Json;

using LearnHub.Tests.Infrastructure;

namespace LearnHub.Tests;

[Collection(ApiCollection.Name)]
public sealed class HealthTests(LearnHubApiFactory factory)
{
    [Fact]
    public async Task Health_ReturnsHealthy_WhenDatabaseIsReachable()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("Healthy", body!["status"].ToString());
    }

    [Fact]
    public async Task SwaggerDocument_IsServed_InTesting()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        Assert.Contains("/api/courses", json, StringComparison.Ordinal);
    }
}
