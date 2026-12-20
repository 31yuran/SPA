using System;
using System.Collections.Generic;
using System.Text;

namespace Comments.Application.Comments.Interfaces
{
    public record CommentPostProcessJob(
    Guid CommentId,
    Guid ParentId,
    string AuthorUserName,
    string AuthorEmail);

    public interface ICommentPostProcessQueue
    {
        Task EnqueueAsync(CommentPostProcessJob job, CancellationToken cancellationToken = default);

        Task<CommentPostProcessJob?> DequeueAsync(CancellationToken cancellationToken = default);

        void Complete();

    }
}
