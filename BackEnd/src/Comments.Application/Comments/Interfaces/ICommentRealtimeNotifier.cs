namespace Comments.Application.Comments.Interfaces;

public interface ICommentRealtimeNotifier
{
    Task NotifyCommentCreatedAsync(
        Guid commentId,
        Guid? parentId,
        Guid? rootId,
        string authorUserName,
        CancellationToken cancellationToken = default);
}
