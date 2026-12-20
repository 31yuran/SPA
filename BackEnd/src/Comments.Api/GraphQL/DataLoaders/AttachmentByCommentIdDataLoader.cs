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
                Item = new AttachmentGraphType
                {
                    Id = a.Id,
                    AttachmentType = a.AttachmentType,
                    OriginalFileName = a.OriginalFileName,
                    ContentType = a.ContentType,
                    SizeBytes = a.SizeBytes,
                    Width = a.Width,
                    Height = a.Height,
                    DownloadUrl = $"/api/attachments/{a.Id}"
                }
            })
            .ToDictionaryAsync(x => x.CommentId, x => x.Item, cancellationToken);
    }
}
