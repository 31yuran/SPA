using Comments.Application.Comments.Contracts;
using System;
using System.Collections.Generic;
using System.Text;

namespace Comments.Application.Comments.Interfaces
{
    public interface ICommentsCache
    {
        Task<PagedResult<CommentDto>> GetOrCreateAsync(
            CommentSortField sortBy,
            SortDirection sortDir,
            int page,
            int pageSize,
            Func<CancellationToken, Task<PagedResult<CommentDto>>> func,
            CancellationToken cancellationToken = default);

        void UpdateVersion();
    }
}
