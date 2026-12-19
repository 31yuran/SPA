using Comments.Application.Comments.Events;

namespace Comments.Application.Comments.Interfaces;

public interface ICommentMessagePublisher
{
    Task PublishCommentCreatedAsync(CommentCreatedEvent message, CancellationToken cancellationToken = default);
}