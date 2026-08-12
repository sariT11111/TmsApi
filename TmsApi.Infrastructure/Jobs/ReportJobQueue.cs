using System.Threading.Channels;

namespace TmsApi.Infrastructure.Jobs;

public sealed class ReportJobQueue
{
    private readonly Channel<ReportJob> _queue =
        Channel.CreateUnbounded<ReportJob>();

    public ValueTask EnqueueAsync(
        ReportJob job,
        CancellationToken ct = default)
    {
        return _queue.Writer.WriteAsync(job, ct);
    }

    public ValueTask<ReportJob> DequeueAsync(
        CancellationToken ct = default)
    {
        return _queue.Reader.ReadAsync(ct);
    }
}