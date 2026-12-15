using System.Net.Http.Headers;

using LearnHub.Application.Auth;
using LearnHub.Domain.Entities;
using LearnHub.Domain.Enums;
using LearnHub.Infrastructure.Persistence;

using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Testcontainers.PostgreSql;

namespace LearnHub.Tests.Infrastructure;

/// <summary>
/// Запускає API в пам'яті (TestServer) з окремою тестовою БД PostgreSQL.
/// Якщо задано TEST_DB_CONNECTION — створюється тимчасова база на цьому сервері (зручно в CI без Docker);
/// інакше піднімається контейнер postgres:16-alpine через Testcontainers.
/// </summary>
public sealed class LearnHubApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _storageRoot = Path.Combine(Path.GetTempPath(), $"learnhub-tests-{Guid.NewGuid():N}");
    private PostgreSqlContainer? _container;
    private string? _adminConnection;
    private string _databaseName = string.Empty;

    public string ConnectionString { get; private set; } = string.Empty;

    public string StorageRoot => _storageRoot;

    /// <summary>Підмінений GitHub для тестів OAuth.</summary>
    public FakeGitHub GitHub { get; } = new();

    public async Task InitializeAsync()
    {
        var external = Environment.GetEnvironmentVariable("TEST_DB_CONNECTION");
        if (!string.IsNullOrWhiteSpace(external))
        {
            _adminConnection = external;
            _databaseName = $"learnhub_test_{Guid.NewGuid():N}";
            ConnectionString = new NpgsqlConnectionStringBuilder(external) { Database = _databaseName }.ConnectionString;
        }
        else
        {
            _container = new PostgreSqlBuilder("postgres:16-alpine").Build();
            await _container.StartAsync();
            ConnectionString = _container.GetConnectionString();
        }

        // Схема створюється тими самими міграціями, що й у робочій БД.
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("FileStorage:RootPath", _storageRoot);
        builder.UseSetting("FileStorage:MaxFileSizeMb", "1");
        builder.UseSetting("Certificates:RenderDelaySeconds", "0");
        builder.UseSetting("Jwt:SigningKey", "integration-tests-signing-key-0123456789abcdef");
        builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost:5173");
        builder.UseSetting("RateLimiting:AuthPermitPerMinute", "1000");
        builder.UseSetting("Authentication:GitHub:ClientId", FakeGitHub.ClientId);
        builder.UseSetting("Authentication:GitHub:ClientSecret", FakeGitHub.ClientSecret);
        builder.UseSetting("Authentication:GitHub:AuthorizationEndpoint", "https://github.test/login/oauth/authorize");
        builder.UseSetting("Authentication:GitHub:TokenEndpoint", "https://github.test/login/oauth/access_token");
        builder.UseSetting("Authentication:GitHub:UserInformationEndpoint", "https://api.github.test/user");
        builder.UseSetting("Authentication:GitHub:UserEmailsEndpoint", "https://api.github.test/user/emails");
        builder.ConfigureTestServices(services =>
            services.Configure<OAuthOptions>("GitHub", o => o.BackchannelHttpHandler = GitHub));
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();

        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
        else if (_adminConnection is not null)
        {
            NpgsqlConnection.ClearAllPools();
            await using var conn = new NpgsqlConnection(_adminConnection);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)", conn);
            await cmd.ExecuteNonQueryAsync();
        }

        if (Directory.Exists(_storageRoot))
        {
            Directory.Delete(_storageRoot, recursive: true);
        }
    }

    /// <summary>HTTP-клієнт з Bearer-токеном для вказаного користувача (за замовчуванням — новий адміністратор).</summary>
    public async Task<HttpClient> CreateClientAsAsync(UserRole role = UserRole.Admin) =>
        (await CreateUserClientAsync(role)).Client;

    /// <summary>Новий користувач з указаною роллю + HTTP-клієнт від його імені.</summary>
    public async Task<(User User, HttpClient Client)> CreateUserClientAsync(UserRole role)
    {
        var user = await WithDbAsync(db => db.UserAsync(role));
        return (user, CreateClientAs(user));
    }

    public HttpClient CreateClientAs(User user)
    {
        var token = Services.GetRequiredService<IJwtTokenService>().CreateAccessToken(user);
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return client;
    }

    /// <summary>Виконати дію з DbContext тестової БД (підготовка даних / перевірка стану).</summary>
    public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await action(db);
    }

    public Task WithDbAsync(Func<AppDbContext, Task> action) =>
        WithDbAsync(async db =>
        {
            await action(db);
            return true;
        });
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<LearnHubApiFactory>
{
    public const string Name = "api";
}
