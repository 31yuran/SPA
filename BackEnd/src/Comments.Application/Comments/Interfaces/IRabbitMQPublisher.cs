using Comments.Application.Comments.Events;

namespace Comments.Application.Comments.Interfaces;

public interface IRabbitMQPublisher
{
    Task PublishCommentCreatedAsync(CommentCreatedEvent message, CancellationToken cancellationToken = default);
}