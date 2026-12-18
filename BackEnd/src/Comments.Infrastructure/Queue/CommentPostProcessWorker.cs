using Comments.Application.Comments.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Text;

namespace Comments.Infrastructure.Queue
{
    public  class CommentPostProcessWorker(
        ICommentPostProcessQueue queue, IServiceScopeFactory scopeFactory,
            ILogger<CommentPostProcessWorker> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (var job in queue.ReadAllAsync(stoppingToken))
            {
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
                    logger.LogError(ex, "Error processing comment {CommentId}.", job.CommentId);
                }
            }
        }

        public override Task StopAsync(CancellationToken cancellationToken)
        {
            queue.Complete();
            return base.StopAsync(cancellationToken);
        }

        private async Task ProcessJobAsync(CommentPostProcessJob job, CancellationToken cancellationToken)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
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
