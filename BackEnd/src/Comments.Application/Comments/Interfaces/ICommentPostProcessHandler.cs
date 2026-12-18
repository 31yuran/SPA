using System;
using System.Collections.Generic;
using System.Text;

namespace Comments.Application.Comments.Interfaces
{
    public interface ICommentPostProcessHandler
    {
        Task HandleAsync(CommentPostProcessJob job, CancellationToken cancellationToken = default);
    }
}
