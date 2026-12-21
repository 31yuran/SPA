using Comments.Application.Comments.Events;
using Comments.Application.Comments.Interfaces;

namespace Comments.Infrastructure.Rabbit;

public sealed class NoOpRabbitMQPublisher : IRabbitMQPublisher
{
    public Task PublishCommentCreatedAsync(
        CommentCreatedEvent message,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
