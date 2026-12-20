using Comments.Application.Comments.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace Comments.Application.Comments.Events
{
    public interface IEventHandler<in TEvent>
    {
        Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken = default);
    }

    public class UpdateVersionCommentsCacheHandler : IEventHandler<CommentCreatedEvent>
    {
        private readonly ICommentsCache _commentsCache;

        public UpdateVersionCommentsCacheHandler(ICommentsCache commentsCache)
        {
            _commentsCache = commentsCache;
        }

        public Task HandleAsync(CommentCreatedEvent domainEvent, CancellationToken cancellationToken = default)
        {
            _commentsCache.UpdateVersion();
            return Task.CompletedTask;
        }
    }

    public class CommentPostAddHandler : IEventHandler<CommentCreatedEvent>
    {
        private readonly ICommentPostProcessQueue _postProcessQueue;

        public CommentPostAddHandler(ICommentPostProcessQueue postProcessQueue)
        {
            _postProcessQueue = postProcessQueue;
        }

        public async Task HandleAsync(CommentCreatedEvent domainEvent, CancellationToken cancellationToken = default)
        {
            if (!domainEvent.ParentId.HasValue)
            {
                return;
            }

            await _postProcessQueue.EnqueueAsync(
                new CommentPostProcessJob(domainEvent.CommentId, domainEvent.ParentId.Value,
                    domainEvent.AuthorUserName, domainEvent.AuthorEmail), cancellationToken);
        }
    }

    public class CommentRealtimeNotifierHandler : IEventHandler<CommentCreatedEvent>
    {
        private readonly ICommentRealtimeNotifier _realtimeNotifier;

        public CommentRealtimeNotifierHandler(ICommentRealtimeNotifier realtimeNotifier)
        {
            _realtimeNotifier = realtimeNotifier;
        }

        public Task HandleAsync(CommentCreatedEvent domainEvent, CancellationToken cancellationToken = default) =>
            _realtimeNotifier.NotifyCommentCreatedAsync(
                domainEvent.CommentId,
                domainEvent.ParentId,
                domainEvent.RootId,
                domainEvent.AuthorUserName,
                cancellationToken);
    }

    public class IndexCommentInElasticsearchHandler : IEventHandler<CommentCreatedEvent>
    {
        private readonly ICommentSearchService _searchService;

        public IndexCommentInElasticsearchHandler(ICommentSearchService searchService)
        {
            _searchService = searchService;
        }

        public Task HandleAsync(CommentCreatedEvent domainEvent, CancellationToken cancellationToken = default) =>
            _searchService.IndexAsync(
                domainEvent.CommentId,
                domainEvent.ParentId,
                domainEvent.RootId,
                domainEvent.AuthorUserName,
                domainEvent.AuthorEmail,
                domainEvent.SanitizedHtml,
                domainEvent.CreatedAt,
                cancellationToken);
    }

    public class PublishCommentCreatedToRabbitMqHandler : IEventHandler<CommentCreatedEvent>
    {
        private readonly ICommentMessagePublisher _messagePublisher;

        public PublishCommentCreatedToRabbitMqHandler(ICommentMessagePublisher messagePublisher)
        {
            _messagePublisher = messagePublisher;
        }

        public Task HandleAsync(CommentCreatedEvent domainEvent, CancellationToken cancellationToken = default) =>
            _messagePublisher.PublishCommentCreatedAsync(domainEvent, cancellationToken);
    }

}
