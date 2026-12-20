using Comments.Api.GraphQL.Types;
using Comments.Infrastructure.DB;
using Microsoft.EntityFrameworkCore;

namespace Comments.Api.GraphQL.DataLoaders;

public sealed class AttachmentByCommentIdDataLoader : BatchDataLoader<Guid, AttachmentGraphType>
{
    private readonly IServiceScopeFactory _scopeFactory;

    public AttachmentByCommentIdDataLoader(
        IServiceScopeFactory scopeFactory,
        IBatchScheduler batchScheduler,
        DataLoaderOptions options)
        : base(batchScheduler, options)
    {
        _scopeFactory = scopeFactory;
    }

    protected override async Task<IReadOnlyDictionary<Guid, AttachmentGraphType>> LoadBatchAsync(
        IReadOnlyList<Guid> keys,
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CommentsDbContext>();

        return await dbContext.Attachments
            .AsNoTracking()
            .Where(a => keys.Contains(a.CommentId))
            .Select(a => new
            {
                a.CommentId,
                Item = new AttachmentGraphType(
                    a.Id,
                    a.AttachmentType,
                    a.OriginalFileName,
                    a.ContentType,
                    a.SizeBytes,
                    a.Width,
                    a.Height,
                    $"/api/attachments/{a.Id}")
            })
            .ToDictionaryAsync(x => x.CommentId, x => x.Item, cancellationToken);
    }
}
