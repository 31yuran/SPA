using Comments.Application.Comments.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Comments.Infrastructure.Queue;

public class CommentPostProcessWorker : BackgroundService
{
    private readonly ICommentPostProcessQueue _queue;
    private readonly ILogger<CommentPostProcessWorker> _logger;

    public CommentPostProcessWorker(
        ICommentPostProcessQueue queue,
        ILogger<CommentPostProcessWorker> logger)
    {
        _queue = queue;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            CommentPostProcessJob? job;
            try
            {
                job = await _queue.DequeueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            if (job is null)
            {
                break;
            }

            _logger.LogInformation(
                "Background notification: {AuthorUserName} replied to comment {ParentId} (reply {CommentId}).",
                job.AuthorUserName,
                job.ParentId,
                job.CommentId);
        }
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        _queue.Complete();
        return base.StopAsync(cancellationToken);
    }
}
