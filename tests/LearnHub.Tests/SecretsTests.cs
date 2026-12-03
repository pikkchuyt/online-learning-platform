using System.Net;
using System.Text.Json;

using LearnHub.Domain.Enums;
using LearnHub.Tests.Infrastructure;


namespace LearnHub.Tests;

[Collection(ApiCollection.Name)]
public sealed class SecretsTests(LearnHubApiFactory factory)
{
    private const string TestKey = "integration-tests-signing-key-0123456789abcdef";
    private const string NewKey = "rotated-signing-key-for-tests-0123456789abcdef";

    [Fact]
    public async Task AfterKeyRotation_OldTokensWork_OnlyWhileOldKeyIsListed()
    {
        // Токен, підписаний поточним (тепер уже «старим») ключем.
        var (_, oldTokenClient) = await factory.CreateUserClientAsync(UserRole.Student);
        var oldToken = oldTokenClient.DefaultRequestHeaders.Authorization;

        await using var rotating = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Jwt:SigningKey", NewKey);
            b.UseSetting("Jwt:PreviousSigningKeys:0", TestKey);
        });
        await using var rotated = factory.WithWebHostBuilder(b => b.UseSetting("Jwt:SigningKey", NewKey));

        var during = rotating.CreateClient();
        during.DefaultRequestHeaders.Authorization = oldToken;
        var after = rotated.CreateClient();
        after.DefaultRequestHeaders.Authorization = oldToken;

        Assert.Equal(HttpStatusCode.OK, (await during.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await after.GetAsync("/api/auth/me")).StatusCode);
    }

    [Theory]
    [InlineData("appsettings.json")]
    [InlineData("appsettings.Development.json")]
    [InlineData("appsettings.Production.json")]
    public void ConfigFiles_ContainNoSecretValues(string file)
    {
        var path = Path.Combine(RepoRoot(), "src", "LearnHub.Api", file);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));

        var leaks = Walk(doc.RootElement, "")
            .Where(p => IsSecretName(p.Path) && p.Value.Length > 0)
            .Select(p => p.Path)
            .ToList();

        Assert.Empty(leaks);
    }

    private static bool IsSecretName(string path) =>
        new[] { "SigningKey", "Secret", "Password", "ConnectionStrings" }.Any(k => path.Contains(k, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<(string Path, string Value)> Walk(JsonElement e, string path) => e.ValueKind switch
    {
        JsonValueKind.Object => e.EnumerateObject().SelectMany(p => Walk(p.Value, $"{path}:{p.Name}")),
        JsonValueKind.Array => e.EnumerateArray().SelectMany((x, i) => Walk(x, $"{path}:{i}")),
        _ => [(path, e.ValueKind == JsonValueKind.String ? e.GetString()! : e.GetRawText())],
    };

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "LearnHub.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
