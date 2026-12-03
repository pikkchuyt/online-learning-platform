using System.Threading.Channels;

using LearnHub.Application.Jobs;

namespace LearnHub.Infrastructure.Jobs;

/// <summary>
/// Обмежена in-memory черга на Channel&lt;T&gt;. У черзі лише Id задач —
/// сам стан зберігається в БД, тому після перезапуску незавершені задачі відновлюються.
/// </summary>
public sealed class ChannelJobQueue : IJobQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateBounded<Guid>(new BoundedChannelOptions(100)
    {
        FullMode = BoundedChannelFullMode.Wait,
        SingleReader = true,
    });

    public ValueTask EnqueueAsync(Guid jobId, CancellationToken ct = default) => _channel.Writer.WriteAsync(jobId, ct);

    public IAsyncEnumerable<Guid> DequeueAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}
