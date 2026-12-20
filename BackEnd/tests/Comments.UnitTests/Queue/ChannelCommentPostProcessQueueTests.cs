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
            var first = new CommentPostProcessJob(Guid.CreateVersion7(), Guid.CreateVersion7(), "Alice", "alice@example.com");
            var second = new CommentPostProcessJob(Guid.CreateVersion7(), Guid.CreateVersion7(), "Bob", "bob@example.com");

            await queue.EnqueueAsync(first);
            await queue.EnqueueAsync(second);
            queue.Complete();

            var items = new List<CommentPostProcessJob>();
            await foreach (var item in queue.ReadAllAsync(CancellationToken.None))
            {
                items.Add(item);
            }

            Assert.Equal(new[] { first, second }, items);
        }

        [Fact]
        public async Task EnqueueAsync_WaitsForReader_WhenChannelIsFull()
        {
            var queue = new ChannelCommentPostProcessQueue(capacity: 1);
            var first = new CommentPostProcessJob(Guid.CreateVersion7(), Guid.CreateVersion7(), "Alice", "alice@example.com");
            var second = new CommentPostProcessJob(Guid.CreateVersion7(), Guid.CreateVersion7(), "Bob", "bob@example.com");

            await queue.EnqueueAsync(first);

            var secondWrite = queue.EnqueueAsync(second).AsTask();
            Assert.False(secondWrite.IsCompleted);

            using var cts = new CancellationTokenSource();
            await using var enumerator = queue.ReadAllAsync(cts.Token).GetAsyncEnumerator(cts.Token);
            Assert.True(await enumerator.MoveNextAsync());
            Assert.Equal(first, enumerator.Current);

            await secondWrite;
            queue.Complete();

            Assert.True(await enumerator.MoveNextAsync());
            Assert.Equal(second, enumerator.Current);
        }
    }
}
