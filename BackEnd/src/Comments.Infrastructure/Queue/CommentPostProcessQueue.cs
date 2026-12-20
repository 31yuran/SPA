using System.Threading.Channels;
using Comments.Application.Comments.Interfaces;

namespace Comments.Infrastructure.Queue;

public class CommentPostProcessQueue : ICommentPostProcessQueue
{
    private readonly Channel<CommentPostProcessJob> _channel =
        Channel.CreateUnbounded<CommentPostProcessJob>();

    public Task EnqueueAsync(CommentPostProcessJob job, CancellationToken cancellationToken = default) =>
        _channel.Writer.WriteAsync(job, cancellationToken).AsTask();

    public async Task<CommentPostProcessJob?> DequeueAsync(CancellationToken cancellationToken = default)
    {
        while (await _channel.Reader.WaitToReadAsync(cancellationToken))
        {
            if (_channel.Reader.TryRead(out var job))
            {
                return job;
            }
        }

        return null;
    }

    public void Complete() => _channel.Writer.TryComplete();
}
