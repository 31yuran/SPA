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
        ValueTask EnqueueAsync(CommentPostProcessJob job, CancellationToken cancellationToken = default);

        IAsyncEnumerable<CommentPostProcessJob> ReadAllAsync(CancellationToken cancellationToken);

        void Complete();

    }
}
