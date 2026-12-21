using Comments.Application.Comments.Events;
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

        services.AddScoped<IEventPublisher, EventPublisher>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, UpdateVersionCommentsCacheHandler>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, CommentPostAddHandler>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, CommentRealtimeNotifierHandler>();

        //services.AddScoped<IEventHandler<CommentCreatedEvent>, IndexCommentInElasticsearchHandler>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, PublishCommentCreatedToRabbitMqHandler>();

        return services;
    }
}
