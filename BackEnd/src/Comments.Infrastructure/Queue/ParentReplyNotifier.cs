using Comments.Application.Comments.Interfaces;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Text;

namespace Comments.Infrastructure.Queue
{
    public class ParentReplyNotifier : IParentReplyNotifier
    {
        private readonly ILogger<ParentReplyNotifier> _logger;

        public ParentReplyNotifier(ILogger<ParentReplyNotifier> logger)
        {
            _logger = logger;
        }

        public Task NotifyAsync(ParentReplyNotification notification, CancellationToken cancellationToken = default)
        {
            _logger.LogInformation(
                "Notify {ParentAuthorEmail}: {ReplyAuthorUserName} replied to comment {ParentCommentId} (reply {CommentId}).",
                notification.ParentAuthorEmail,
                notification.ReplyAuthorUserName,
                notification.ParentCommentId,
                notification.CommentId);

            return Task.CompletedTask;
        }
    }
}
