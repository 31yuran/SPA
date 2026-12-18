using Comments.Application.Comments.Interfaces;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Text;

namespace Comments.Infrastructure.Queue
{
    public class ParentReplyNotifier(ILogger<ParentReplyNotifier> logger) : IParentReplyNotifier
    {
        public Task NotifyAsync(ParentReplyNotification notification, CancellationToken cancellationToken = default)
        {
            logger.LogInformation(
                "Notify {ParentAuthorEmail}: {ReplyAuthorUserName} replied to comment {ParentCommentId} (reply {CommentId}).",
                notification.ParentAuthorEmail,
                notification.ReplyAuthorUserName,
                notification.ParentCommentId,
                notification.CommentId);

            return Task.CompletedTask;
        }
    }
}
