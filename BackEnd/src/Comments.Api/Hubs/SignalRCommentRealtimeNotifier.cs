using Comments.Application.Comments.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace Comments.Api.Hubs;

public class SignalRCommentRealtimeNotifier(
    IHubContext<CommentsHub> hubContext) : ICommentRealtimeNotifier
{
    public Task NotifyCommentCreatedAsync(Guid commentId, Guid? parentId, Guid? rootId, string authorUserName,
        CancellationToken cancellationToken = default) =>
            hubContext.Clients.All.SendAsync("CommentCreated",
                new
                {
                    commentId,
                    parentId,
                    rootId,
                    authorUserName
                },
                cancellationToken);
}
