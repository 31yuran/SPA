using System.Text.Json;
using Comments.Application.Comments.Contracts;
using Comments.Application.Comments.Interfaces;
using StackExchange.Redis;

namespace Comments.Infrastructure.Caching;

public class RedisCommentsCache : ICommentsCache
{
    private const string VersionKey = "comments:version";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
    private readonly IConnectionMultiplexer _redis;

    public RedisCommentsCache(IConnectionMultiplexer redis)
    {
        _redis = redis;
    }

    public async Task<PagedResult<CommentDto>> GetOrCreateAsync(
        CommentSortField sortBy,
        SortDirection sortDir,
        int page,
        int pageSize,
        Func<CancellationToken, Task<PagedResult<CommentDto>>> loadFromDBfunc,
        CancellationToken cancellationToken = default)
    {
        var db = _redis.GetDatabase();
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

        var result = await loadFromDBfunc(cancellationToken);
        var json = JsonSerializer.Serialize(result);
        await db.StringSetAsync(key, json, CacheDuration);
        return result;
    }

    public void UpdateVersion()
    {
        _redis.GetDatabase().StringIncrement(VersionKey);
    }
}
