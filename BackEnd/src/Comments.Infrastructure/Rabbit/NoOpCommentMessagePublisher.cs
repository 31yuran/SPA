using Comments.Application.Comments.Events;
using Comments.Application.Comments.Interfaces;

namespace Comments.Infrastructure.Rabbit;

public sealed class NoOpCommentMessagePublisher : ICommentMessagePublisher
{
    public Task PublishCommentCreatedAsync(
        CommentCreatedEvent message,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
