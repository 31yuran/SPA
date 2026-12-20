using Comments.Api.GraphQL.Types;
using Comments.Infrastructure.DB;
using Microsoft.EntityFrameworkCore;

namespace Comments.Api.GraphQL.DataLoaders;

public sealed class RepliesByParentDataLoader : GroupedDataLoader<Guid, CommentGraphType>
{
    private readonly IServiceScopeFactory _scopeFactory;

    public RepliesByParentDataLoader(
        IServiceScopeFactory scopeFactory,
        IBatchScheduler batchScheduler,
        DataLoaderOptions options)
        : base(batchScheduler, options)
    {
        _scopeFactory = scopeFactory;
    }

    protected override async Task<ILookup<Guid, CommentGraphType>> LoadGroupedBatchAsync(
        IReadOnlyList<Guid> keys,
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CommentsDbContext>();

        var rows = await dbContext.Comments
            .AsNoTracking()
            .Where(c => c.ParentId != null && keys.Contains(c.ParentId.Value))
            .OrderBy(c => c.CreatedAt)
            .ThenBy(c => c.Id)
            .Select(c => new
            {
                ParentId = c.ParentId!.Value,
                Item = new CommentGraphType
                {
                    Id = c.Id,
                    ParentId = c.ParentId,
                    RootId = c.RootId,
                    AuthorId = c.AuthorId,
                    SanitizedHtml = c.SanitizedHtml,
                    Depth = c.Depth,
                    CreatedAt = c.CreatedAt
                }
            })
            .ToListAsync(cancellationToken);

        return rows.ToLookup(x => x.ParentId, x => x.Item);
    }
}
