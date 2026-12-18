using System.Text.Json;
using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Interfaces;
using StackExchange.Redis;

namespace Comments.Infrastructure.Caching;

public class RedisCommentsCache(IConnectionMultiplexer redis) : ICommentsCache
{
    private const string VersionKey = "comments:version";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public async Task<PagedResult<CommentDto>> GetOrCreateAsync(
        CommentSortField sortBy,
        SortDirection sortDir,
        int page,
        int pageSize,
        Func<CancellationToken, Task<PagedResult<CommentDto>>> func,
        CancellationToken cancellationToken = default)
    {
        var db = redis.GetDatabase();
        var versionValue = await db.StringGetAsync(VersionKey);
        var version = versionValue.HasValue ? (long)versionValue : 0;

        var key = $"comments:v{version}:{sortBy}:{sortDir}:{page}:{pageSize}";
        var cachedJson = await db.StringGetAsync(key);
        if (cachedJson.HasValue)
        {
            var cached = JsonSerializer.Deserialize<PagedResult<CommentDto>>(cachedJson.ToString());
            if (cached is not null)
            {
                return cached;
            }
        }

        var result = await func(cancellationToken);
        var json = JsonSerializer.Serialize(result);
        await db.StringSetAsync(key, json, CacheDuration);
        return result;
    }

    public void Invalidate()
    {
        redis.GetDatabase().StringIncrement(VersionKey);
    }
}
