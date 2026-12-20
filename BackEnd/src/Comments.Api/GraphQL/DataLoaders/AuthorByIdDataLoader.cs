using Comments.Api.GraphQL.Types;
using Comments.Infrastructure.DB;
using Microsoft.EntityFrameworkCore;

namespace Comments.Api.GraphQL.DataLoaders;

public sealed class AuthorByIdDataLoader : BatchDataLoader<Guid, AuthorGraphType>
{
    private readonly IServiceScopeFactory _scopeFactory;

    public AuthorByIdDataLoader(
        IServiceScopeFactory scopeFactory,
        IBatchScheduler batchScheduler,
        DataLoaderOptions options)
        : base(batchScheduler, options)
    {
        _scopeFactory = scopeFactory;
    }

    protected override async Task<IReadOnlyDictionary<Guid, AuthorGraphType>> LoadBatchAsync(
        IReadOnlyList<Guid> keys,
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CommentsDbContext>();

        return await dbContext.ClientIdentities
            .AsNoTracking()
            .Where(a => keys.Contains(a.Id))
            .Select(a => new AuthorGraphType
            {
                Id = a.Id,
                UserName = a.UserName,
                Email = a.Email,
                HomePage = a.HomePage
            })
            .ToDictionaryAsync(a => a.Id, cancellationToken);
    }
}
