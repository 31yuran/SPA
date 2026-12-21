using System.Collections.Concurrent;
using Comments.Application.Comments.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace Comments.Api.Hubs;

public class SignalRCommentRealtimeNotifier : ICommentRealtimeNotifier
{
    private readonly IHubContext<CommentsHub> _hubContext;
    private readonly ILogger<SignalRCommentRealtimeNotifier> _logger;

    public SignalRCommentRealtimeNotifier(
        IHubContext<CommentsHub> hubContext,
        ILogger<SignalRCommentRealtimeNotifier> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public Task NotifyCommentCreatedAsync(Guid commentId, Guid? parentId, Guid? rootId, string authorUserName,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Sending SignalR CommentCreated for {CommentId} by {AuthorUserName} (active connections: {ActiveConnections}).",
            commentId,
            authorUserName,
            CommentsHub.ActiveConnectionCount);

        return _hubContext.Clients.All.SendAsync("CommentCreated",
            new { commentId, parentId, rootId, authorUserName },
            cancellationToken);
    }
}

public class CommentsHub : Hub
{
    private static readonly ConcurrentDictionary<string, byte> ActiveConnections = new();
    private readonly ILogger<CommentsHub> _logger;

    public CommentsHub(ILogger<CommentsHub> logger)
    {
        _logger = logger;
    }

    public static int ActiveConnectionCount => ActiveConnections.Count;

    public override Task OnConnectedAsync()
    {
        ActiveConnections[Context.ConnectionId] = 0;
        _logger.LogInformation(
            "SignalR client connected: {ConnectionId}. Active connections: {ActiveConnections}.",
            Context.ConnectionId,
            ActiveConnections.Count);

        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        ActiveConnections.TryRemove(Context.ConnectionId, out _);
        _logger.LogInformation(
            "SignalR client disconnected: {ConnectionId}. Active connections: {ActiveConnections}.",
            Context.ConnectionId,
            ActiveConnections.Count);

        return base.OnDisconnectedAsync(exception);
    }
}
