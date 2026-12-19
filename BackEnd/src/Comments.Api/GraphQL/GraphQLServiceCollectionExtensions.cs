using Comments.Api.GraphQL.DataLoaders;
using HotChocolate.Execution.Configuration;

namespace Comments.Api.GraphQL;

public static class GraphQLServiceCollectionExtensions
{
    public const int MaxQueryDepth = 5;

    public static IRequestExecutorBuilder AddCommentsGraphQL(this IServiceCollection services) =>
        services
            .AddGraphQLServer()
            .AddQueryType<CommentQueries>()
            .AddMutationType<CommentMutations>()
            .AddDataLoader<AuthorByIdDataLoader>()
            .AddDataLoader<AttachmentByCommentIdDataLoader>()
            .AddDataLoader<RepliesByParentDataLoader>()
            .AddMaxExecutionDepthRule(MaxQueryDepth);
}
