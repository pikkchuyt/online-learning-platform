using LearnHub.Application.Certificates;
using LearnHub.Application.Jobs;
using LearnHub.Domain.Interfaces;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LearnHub.Infrastructure.Jobs;

/// <summary>
/// Фоновий обробник (BackgroundService): живе весь час роботи застосунку, читає Id задач із черги
/// і виконує їх у власному DI-scope, незалежно від HTTP-запиту, який їх створив.
/// </summary>
public sealed partial class JobWorker(IJobQueue queue, IServiceScopeFactory scopes, ILogger<JobWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RequeueUnfinishedAsync(stoppingToken);

        await foreach (var jobId in queue.DequeueAllAsync(stoppingToken))
        {
            try
            {
                // DbContext — scoped, а BackgroundService — singleton, тому scope створюється на кожну задачу.
                await using var scope = scopes.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<ICertificateService>();
                LogStarted(logger, jobId);
                await service.ProcessAsync(jobId, stoppingToken);
                LogFinished(logger, jobId);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Помилка однієї задачі не повинна зупиняти обробник.
                LogFailed(logger, ex, jobId);
            }
        }
    }

    private async Task RequeueUnfinishedAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var jobs = scope.ServiceProvider.GetRequiredService<IJobRepository>();
            foreach (var id in await jobs.GetUnfinishedIdsAsync(ct))
            {
                await queue.EnqueueAsync(id, ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogRequeueFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Job {JobId} started")]
    private static partial void LogStarted(ILogger logger, Guid jobId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Job {JobId} finished")]
    private static partial void LogFinished(ILogger logger, Guid jobId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Job {JobId} crashed")]
    private static partial void LogFailed(ILogger logger, Exception ex, Guid jobId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not re-enqueue unfinished jobs on startup")]
    private static partial void LogRequeueFailed(ILogger logger, Exception ex);
}
