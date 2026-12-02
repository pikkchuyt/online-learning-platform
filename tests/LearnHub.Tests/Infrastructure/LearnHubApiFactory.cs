using LearnHub.Infrastructure.Persistence;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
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
