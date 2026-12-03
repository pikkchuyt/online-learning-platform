namespace LearnHub.Application.Jobs;

/// <summary>Черга фонових задач усередині процесу (без зовнішнього брокера).</summary>
public interface IJobQueue
{
    ValueTask EnqueueAsync(Guid jobId, CancellationToken ct = default);
    IAsyncEnumerable<Guid> DequeueAllAsync(CancellationToken ct);
}

public sealed record JobDto(
    Guid Id,
    string Type,
    string Status,
    Guid TargetId,
    Guid? ResultId,
    string? ResultUrl,
    string? Error,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt);

public static class JobTypes
{
    public const string Certificate = "certificate";
}
