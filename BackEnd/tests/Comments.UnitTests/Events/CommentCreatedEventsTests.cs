using Comments.Application;
using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Events;
using Comments.Application.Comments.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Comments.UnitTests.Events;

public class CommentCreatedEventsTests
{
    [Fact]
    public async Task PublishAsync_InvokesAllHandlers_ForReplyComment()
    {
        var cache = new RecordingCommentsCache();
        var queue = new RecordingQueue();

        var services = new ServiceCollection();
        services.AddScoped<ICommentsCache>(_ => cache);
        services.AddScoped<ICommentPostProcessQueue>(_ => queue);
        services.AddScoped<IEventPublisher, ServiceProviderEventPublisher>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, InvalidateCommentsCacheHandler>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, EnqueueCommentPostProcessHandler>();

        var realtime = new RecordingRealtimeNotifier();
        var messagePublisher = new RecordingMessagePublisher();
        services.AddScoped<ICommentRealtimeNotifier>(_ => realtime);
        services.AddScoped<ICommentMessagePublisher>(_ => messagePublisher);
        services.AddScoped<IEventHandler<CommentCreatedEvent>, BroadcastCommentRealtimeHandler>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, PublishCommentCreatedToRabbitMqHandler>();


        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();

        var commentId = Guid.CreateVersion7();
        var parentId = Guid.CreateVersion7();
        var rootId = Guid.CreateVersion7();
        var createdAt = DateTime.UtcNow;

        await publisher.PublishAsync(
            new CommentCreatedEvent(commentId, parentId, rootId, "Alice", "alice@example.com", "Hello", createdAt));

        Assert.Equal(1, cache.InvalidateCalls);
        var job = Assert.Single(queue.Jobs);
        Assert.Equal(commentId, job.CommentId);
        Assert.Equal(parentId, job.ParentId);
        Assert.Equal("Alice", job.AuthorUserName);
        Assert.Equal("alice@example.com", job.AuthorEmail);

        var realtimeNotification = Assert.Single(realtime.Notifications);
        Assert.Equal(commentId, realtimeNotification.CommentId);
        Assert.Equal(parentId, realtimeNotification.ParentId);
        Assert.Equal(rootId, realtimeNotification.RootId);
        Assert.Equal("Alice", realtimeNotification.AuthorUserName);

        var publishedEvent = Assert.Single(messagePublisher.Published);
        Assert.Equal(commentId, publishedEvent.CommentId);
        Assert.Equal(parentId, publishedEvent.ParentId);
        Assert.Equal(rootId, publishedEvent.RootId);
        Assert.Equal("Alice", publishedEvent.AuthorUserName);
        Assert.Equal("alice@example.com", publishedEvent.AuthorEmail);
        Assert.Equal("Hello", publishedEvent.SanitizedHtml);
        Assert.Equal(createdAt, publishedEvent.CreatedAt);
    }

    [Fact]
    public void AddApplication_RegistersRabbitMqAndChannelHandlers_WithoutSyncElasticsearchHandler()
    {
        var services = new ServiceCollection();
        services.AddApplication();
        services.AddScoped<ICommentsCache, RecordingCommentsCache>();
        services.AddScoped<ICommentPostProcessQueue, RecordingQueue>();
        services.AddScoped<ICommentRealtimeNotifier, RecordingRealtimeNotifier>();
        services.AddScoped<ICommentMessagePublisher, RecordingMessagePublisher>();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var handlers = scope.ServiceProvider.GetServices<IEventHandler<CommentCreatedEvent>>().ToList();

        Assert.Contains(handlers, h => h is EnqueueCommentPostProcessHandler);
        Assert.Contains(handlers, h => h is BroadcastCommentRealtimeHandler);
        Assert.Contains(handlers, h => h is PublishCommentCreatedToRabbitMqHandler);
        Assert.DoesNotContain(handlers, h => h is IndexCommentInElasticsearchHandler);
    }

    [Fact]
    public async Task EnqueueHandler_SkipsQueue_ForRootComment()
    {
        var queue = new RecordingQueue();
        var handler = new EnqueueCommentPostProcessHandler(queue);

        await handler.HandleAsync(
            new CommentCreatedEvent(Guid.CreateVersion7(), null, null, "Alice", "alice@example.com", "Hello", DateTime.UtcNow));

        Assert.Empty(queue.Jobs);
    }

    private class RecordingCommentsCache : ICommentsCache
    {
        public int InvalidateCalls { get; private set; }

        public Task<PagedResult<CommentDto>> GetOrCreateAsync(
            CommentSortField sortBy,
            SortDirection sortDir,
            int page,
            int pageSize,
            Func<CancellationToken, Task<PagedResult<CommentDto>>> func,
            CancellationToken cancellationToken = default) =>
            func(cancellationToken);

        public void Invalidate() => InvalidateCalls++;
    }

    private class RecordingQueue : ICommentPostProcessQueue
    {
        public List<CommentPostProcessJob> Jobs { get; } = new();

        public ValueTask EnqueueAsync(CommentPostProcessJob job, CancellationToken cancellationToken = default)
        {
            Jobs.Add(job);
            return ValueTask.CompletedTask;
        }

        public IAsyncEnumerable<CommentPostProcessJob> ReadAllAsync(CancellationToken cancellationToken) =>
            throw new NotImplementedException();

        public void Complete() => throw new NotImplementedException();
    }

    private record SentRealtimeEvent(Guid CommentId, Guid? ParentId, Guid? RootId, string AuthorUserName);

    private class RecordingRealtimeNotifier : ICommentRealtimeNotifier
    {
        public List<SentRealtimeEvent> Notifications { get; } = new();

        public Task NotifyCommentCreatedAsync(
            Guid commentId,
            Guid? parentId,
            Guid? rootId,
            string authorUserName,
            CancellationToken cancellationToken = default)
        {
            Notifications.Add(new SentRealtimeEvent(commentId, parentId, rootId, authorUserName));
            return Task.CompletedTask;
        }
    }

    private class RecordingMessagePublisher : ICommentMessagePublisher
    {
        public List<CommentCreatedEvent> Published { get; } = new();

        public Task PublishCommentCreatedAsync(
            CommentCreatedEvent message,
            CancellationToken cancellationToken = default)
        {
            Published.Add(message);
            return Task.CompletedTask;
        }
    }
}
