using Comments.Application.Comments.Services;
using Comments.Application.Security;
using Microsoft.Extensions.DependencyInjection;

namespace Comments.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<IXhtmlCommentValidator, XhtmlCommentValidator>();
        services.AddScoped<ICommentService, CommentService>();
        return services;
    }
}
