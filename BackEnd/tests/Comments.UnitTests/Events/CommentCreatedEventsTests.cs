using Comments.Application;
using Comments.Application.Comments.Events;
using Comments.Application.Comments.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace Comments.UnitTests.Events;

public class CommentCreatedEventsTests
{
    [Fact]
    public async Task PublishAsync_InvokesAllHandlers_ForReplyComment()
    {
        var cacheMock = new Mock<ICommentsCache>();
        var queueMock = new Mock<ICommentPostProcessQueue>();
        var realtimeMock = new Mock<ICommentRealtimeNotifier>();
        var messagePublisherMock = new Mock<IRabbitMQPublisher>();

        var services = new ServiceCollection();
        services.AddScoped(_ => cacheMock.Object);
        services.AddScoped(_ => queueMock.Object);
        services.AddScoped(_ => realtimeMock.Object);
        services.AddScoped(_ => messagePublisherMock.Object);
        services.AddScoped<IEventPublisher, EventPublisher>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, UpdateVersionCommentsCacheHandler>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, CommentPostAddHandler>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, CommentRealtimeNotifierHandler>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, PublishCommentCreatedToRabbitMqHandler>();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();

        var commentId = Guid.NewGuid();
        var parentId = Guid.NewGuid();
        var rootId = Guid.NewGuid();
        var createdAt = DateTime.UtcNow;
        var evt = new CommentCreatedEvent(commentId, parentId, rootId, "Alice", "alice@example.com", "Hello", createdAt);

        await publisher.PublishAsync(evt);

        cacheMock.Verify(x => x.UpdateVersion(), Times.Once);
        queueMock.Verify(x => x.EnqueueAsync(
            It.Is<CommentPostProcessJob>(j =>
                j.CommentId == commentId &&
                j.ParentId == parentId &&
                j.AuthorUserName == "Alice" &&
                j.AuthorEmail == "alice@example.com"),
            It.IsAny<CancellationToken>()), Times.Once);
        realtimeMock.Verify(x => x.NotifyCommentCreatedAsync(
            commentId, parentId, rootId, "Alice", It.IsAny<CancellationToken>()), Times.Once);
        messagePublisherMock.Verify(x => x.PublishCommentCreatedAsync(
            evt, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public void AddApplication_RegistersRabbitMqAndChannelHandlers_WithoutSyncElasticsearchHandler()
    {
        var services = new ServiceCollection();
        services.AddApplication();
        services.AddScoped(_ => Mock.Of<ICommentsCache>());
        services.AddScoped(_ => Mock.Of<ICommentPostProcessQueue>());
        services.AddScoped(_ => Mock.Of<ICommentRealtimeNotifier>());
        services.AddScoped(_ => Mock.Of<IRabbitMQPublisher>());

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var handlers = scope.ServiceProvider.GetServices<IEventHandler<CommentCreatedEvent>>().ToList();

        Assert.Contains(handlers, h => h is CommentPostAddHandler);
        Assert.Contains(handlers, h => h is CommentRealtimeNotifierHandler);
        Assert.Contains(handlers, h => h is PublishCommentCreatedToRabbitMqHandler);
        Assert.DoesNotContain(handlers, h => h is IndexCommentInElasticsearchHandler);
    }

    [Fact]
    public async Task EnqueueHandler_SkipsQueue_ForRootComment()
    {
        var queueMock = new Mock<ICommentPostProcessQueue>();
        var handler = new CommentPostAddHandler(queueMock.Object);

        await handler.HandleAsync(
            new CommentCreatedEvent(Guid.NewGuid(), null, null, "Alice", "alice@example.com", "Hello", DateTime.UtcNow));

        queueMock.Verify(x => x.EnqueueAsync(
            It.IsAny<CommentPostProcessJob>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
