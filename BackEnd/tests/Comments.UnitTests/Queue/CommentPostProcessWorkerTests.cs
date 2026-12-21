using Comments.Application.Comments.Interfaces;
using Comments.Infrastructure.Queue;
using Microsoft.Extensions.Logging.Abstractions;

namespace Comments.UnitTests.Queue;

public class CommentPostProcessWorkerTests
{
    [Fact]
    public async Task ExecuteAsync_DrainsQueuedJobsUntilCompleted()
    {
        var queue = new CommentPostProcessQueue();
        using var worker = new CommentPostProcessWorker(
            queue,
            NullLogger<CommentPostProcessWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);

        await queue.EnqueueAsync(new CommentPostProcessJob(Guid.NewGuid(), Guid.NewGuid(), "Alice", "alice@example.com"));
        await queue.EnqueueAsync(new CommentPostProcessJob(Guid.NewGuid(), Guid.NewGuid(), "Bob", "bob@example.com"));

        queue.Complete();
        await worker.ExecuteTask!;
        await worker.StopAsync(CancellationToken.None);

        Assert.Null(await queue.DequeueAsync(CancellationToken.None));
    }
}
