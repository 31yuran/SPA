using Comments.Api.GraphQL.Types;
using Comments.Infrastructure.DB;
using Microsoft.EntityFrameworkCore;

namespace Comments.Api.GraphQL.DataLoaders;

public sealed class AuthorByIdDataLoader(
    IServiceScopeFactory scopeFactory,
    IBatchScheduler batchScheduler,
    DataLoaderOptions options)
    : BatchDataLoader<Guid, AuthorGraphType>(batchScheduler, options)
{
    protected override async Task<IReadOnlyDictionary<Guid, AuthorGraphType>> LoadBatchAsync(
        IReadOnlyList<Guid> keys,
        CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CommentsDbContext>();

        return await dbContext.ClientIdentities
            .AsNoTracking()
            .Where(a => keys.Contains(a.Id))
            .Select(a => new AuthorGraphType(a.Id, a.UserName, a.Email, a.HomePage))
            .ToDictionaryAsync(a => a.Id, cancellationToken);
    }
}
