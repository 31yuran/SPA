using Comments.Application.Comments.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Text;

namespace Comments.Infrastructure.Queue
{
    public class CommentPostProcessWorker : BackgroundService
    {
        private readonly ICommentPostProcessQueue _queue;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<CommentPostProcessWorker> _logger;

        public CommentPostProcessWorker(
            ICommentPostProcessQueue queue,
            IServiceScopeFactory scopeFactory,
            ILogger<CommentPostProcessWorker> logger)
        {
            _queue = queue;
            _scopeFactory = scopeFactory;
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

                try
                {
                    await ProcessJobAsync(job, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing comment {CommentId}.", job.CommentId);
                }
            }
        }

        public override Task StopAsync(CancellationToken cancellationToken)
        {
            _queue.Complete();
            return base.StopAsync(cancellationToken);
        }

        private async Task ProcessJobAsync(CommentPostProcessJob job, CancellationToken cancellationToken)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ICommentRepository>();
            var notifier = scope.ServiceProvider.GetRequiredService<IParentReplyNotifier>();

            var parent = await repository.GetByIdWithAuthorAsync(job.ParentId, cancellationToken);
            if (parent is null || string.Equals(parent.Author.Email, job.AuthorEmail, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            await notifier.NotifyAsync(
                new ParentReplyNotification(
                    job.CommentId,
                    parent.Id,
                    parent.Author.Email,
                    parent.Author.UserName,
                    job.AuthorUserName),
                cancellationToken);
        }
    }
}
