using Comments.Application.Comments.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace Comments.Api.Hubs;

public class SignalRCommentRealtimeNotifier : ICommentRealtimeNotifier
{
    private readonly IHubContext<CommentsHub> _hubContext;

    public SignalRCommentRealtimeNotifier(IHubContext<CommentsHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task NotifyCommentCreatedAsync(Guid commentId, Guid? parentId, Guid? rootId, string authorUserName,
        CancellationToken cancellationToken = default) =>
            _hubContext.Clients.All.SendAsync("CommentCreated",
                new
                {
                    commentId,
                    parentId,
                    rootId,
                    authorUserName
                },
                cancellationToken);
}
