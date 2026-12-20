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
}
