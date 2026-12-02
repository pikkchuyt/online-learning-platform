using LearnHub.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LearnHub.Infrastructure.Jobs;

/// <summary>Раз на годину видаляє прострочені refresh-токени та записи відкликаних access-токенів.</summary>
public sealed partial class TokenCleanupWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<TokenCleanupWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var now = clock.GetUtcNow().UtcDateTime;
                var refresh = await db.RefreshTokens.Where(t => t.ExpiresAt < now.AddDays(-1)).ExecuteDeleteAsync(stoppingToken);
                var access = await db.RevokedAccessTokens.Where(t => t.ExpiresAt < now).ExecuteDeleteAsync(stoppingToken);
                LogCleaned(logger, refresh, access);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Token cleanup: {Refresh} refresh, {Access} revoked access tokens removed")]
    private static partial void LogCleaned(ILogger logger, int refresh, int access);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Token cleanup failed")]
    private static partial void LogFailed(ILogger logger, Exception ex);
}
