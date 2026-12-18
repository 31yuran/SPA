using System;
using System.Collections.Generic;
using System.Text;

namespace Comments.Application.Comments.Interfaces
{

    public sealed record ParentReplyNotification(
        Guid CommentId,
        Guid ParentCommentId,
        string ParentAuthorEmail,
        string ParentAuthorUserName,
        string ReplyAuthorUserName);

    public interface IParentReplyNotifier
    {
        Task NotifyAsync(ParentReplyNotification notification, CancellationToken cancellationToken = default);
    }
}
