using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Text;

namespace Comments.Infrastructure.Caching
{
    public class MemoryCommentsCache : ICommentsCache
    {
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
        private readonly IMemoryCache _cache;
        private long _version;

        public MemoryCommentsCache(IMemoryCache cache)
        {
            _cache = cache;
        }

        public async Task<PagedResult<CommentDto>> GetOrCreateAsync(CommentSortField sortBy,
            SortDirection sortDir, int page, int pageSize,
            Func<CancellationToken, Task<PagedResult<CommentDto>>> func,
            CancellationToken cancellationToken = default)
        {
            var cacheKey = BuildKey(sortBy, sortDir, page, pageSize);

            if (_cache.TryGetValue(cacheKey, out PagedResult<CommentDto>? cached) && cached is not null)
            {
                return cached;
            }

            var result = await func(cancellationToken);
            _cache.Set(cacheKey, result, CacheDuration);
            return result;
        }

        public void UpdateVersion() => Interlocked.Increment(ref _version);

        private string BuildKey(CommentSortField sortBy, SortDirection sortDir, int page, int pageSize)
        {
            var version = Interlocked.Read(ref _version);
            return $"comments:v{version}:{sortBy}:{sortDir}:{page}:{pageSize}";
        }
    }
}
