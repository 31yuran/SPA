using Comments.Application.Comments.Interfaces;
using Comments.Infrastructure.Queue;
using System;
using System.Collections.Generic;
using System.Text;

namespace Comments.UnitTests.Queue
{
    public class ChannelCommentPostProcessQueueTests
    {
        [Fact]
        public async Task EnqueueAndRead_PreservesFifoOrder()
        {
            var queue = new ChannelCommentPostProcessQueue(capacity: 4);
            var first = new CommentPostProcessJob(Guid.NewGuid(), Guid.NewGuid(), "Alice", "alice@example.com");
            var second = new CommentPostProcessJob(Guid.NewGuid(), Guid.NewGuid(), "Bob", "bob@example.com");

            await queue.EnqueueAsync(first);
            await queue.EnqueueAsync(second);
            queue.Complete();

            var items = new List<CommentPostProcessJob>();
            while (await queue.DequeueAsync(CancellationToken.None) is { } item)
            {
                items.Add(item);
            }

            Assert.Equal(new[] { first, second }, items);
        }

        [Fact]
        public async Task EnqueueAsync_WaitsForReader_WhenChannelIsFull()
        {
            var queue = new ChannelCommentPostProcessQueue(capacity: 1);
            var first = new CommentPostProcessJob(Guid.NewGuid(), Guid.NewGuid(), "Alice", "alice@example.com");
            var second = new CommentPostProcessJob(Guid.NewGuid(), Guid.NewGuid(), "Bob", "bob@example.com");

            await queue.EnqueueAsync(first);

            var secondWrite = queue.EnqueueAsync(second);
            Assert.False(secondWrite.IsCompleted);

            using var cts = new CancellationTokenSource();
            Assert.Equal(first, await queue.DequeueAsync(cts.Token));

            await secondWrite;
            queue.Complete();

            Assert.Equal(second, await queue.DequeueAsync(cts.Token));
            Assert.Null(await queue.DequeueAsync(cts.Token));
        }
    }
}
