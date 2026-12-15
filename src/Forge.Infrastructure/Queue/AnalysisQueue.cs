using System.Threading.Channels;

namespace Forge.Infrastructure.Queue;

/// <summary>Producer side of the analysis queue. On Azure this would be backed by Service Bus.</summary>
public interface IAnalysisQueue
{
    ValueTask EnqueueAsync(Guid jobId, CancellationToken ct = default);
    IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken ct);
}

/// <summary>In-process producer/consumer queue: endpoints write job ids, the worker reads them.</summary>
public class ChannelAnalysisQueue : IAnalysisQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });

    public ValueTask EnqueueAsync(Guid jobId, CancellationToken ct = default) => _channel.Writer.WriteAsync(jobId, ct);

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}
