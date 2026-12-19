using Comments.Application.Comments.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace Comments.Application.Comments.Events
{
    public class InvalidateCommentsCacheHandler(
        ICommentsCache commentsCache) : IEventHandler<CommentCreatedEvent>
    {
        public Task HandleAsync(CommentCreatedEvent domainEvent, CancellationToken cancellationToken = default)
        {
            commentsCache.Invalidate();
            return Task.CompletedTask;
        }
    }

    public class EnqueueCommentPostProcessHandler(
        ICommentPostProcessQueue postProcessQueue) : IEventHandler<CommentCreatedEvent>
    {
        public async Task HandleAsync(CommentCreatedEvent domainEvent, CancellationToken cancellationToken = default)
        {
            if (!domainEvent.ParentId.HasValue)
            {
                return;
            }

            await postProcessQueue.EnqueueAsync(
                new CommentPostProcessJob(domainEvent.CommentId,domainEvent.ParentId.Value,
                    domainEvent.AuthorUserName, domainEvent.AuthorEmail), cancellationToken);
        }
    }

    public class BroadcastCommentRealtimeHandler(
        ICommentRealtimeNotifier realtimeNotifier) : IEventHandler<CommentCreatedEvent>
    {
        public Task HandleAsync(CommentCreatedEvent domainEvent, CancellationToken cancellationToken = default) =>
            realtimeNotifier.NotifyCommentCreatedAsync(
                domainEvent.CommentId,
                domainEvent.ParentId,
                domainEvent.RootId,
                domainEvent.AuthorUserName,
                cancellationToken);
    }

    public class IndexCommentInElasticsearchHandler(
        ICommentSearchService searchService) : IEventHandler<CommentCreatedEvent>
    {
        public Task HandleAsync(CommentCreatedEvent domainEvent, CancellationToken cancellationToken = default) =>
            searchService.IndexAsync(
                domainEvent.CommentId,
                domainEvent.ParentId,
                domainEvent.RootId,
                domainEvent.AuthorUserName,
                domainEvent.AuthorEmail,
                domainEvent.SanitizedHtml,
                domainEvent.CreatedAt,
                cancellationToken);
    }

    public class PublishCommentCreatedToRabbitMqHandler(
        ICommentMessagePublisher messagePublisher) : IEventHandler<CommentCreatedEvent>
    {
        public Task HandleAsync(CommentCreatedEvent domainEvent, CancellationToken cancellationToken = default) =>
            messagePublisher.PublishCommentCreatedAsync(domainEvent, cancellationToken);
    }

}
