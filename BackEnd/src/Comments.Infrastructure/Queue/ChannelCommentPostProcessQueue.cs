using Comments.Application.Comments.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Channels;

namespace Comments.Infrastructure.Queue
{
    public class ChannelCommentPostProcessQueue : ICommentPostProcessQueue
    {
        private readonly Channel<CommentPostProcessJob> _channel;

        public ChannelCommentPostProcessQueue(int capacity = 1000)
        {
            if (capacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), "Queue capacity must be positive.");
            }

            _channel = Channel.CreateBounded<CommentPostProcessJob>(new BoundedChannelOptions(capacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false
            });
        }

        public ValueTask EnqueueAsync(CommentPostProcessJob job, CancellationToken cancellationToken = default) =>
            _channel.Writer.WriteAsync(job, cancellationToken);

        public IAsyncEnumerable<CommentPostProcessJob> ReadAllAsync(CancellationToken cancellationToken) =>
            _channel.Reader.ReadAllAsync(cancellationToken);

        public void Complete() => _channel.Writer.TryComplete();
    }
}
