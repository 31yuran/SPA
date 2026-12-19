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

        services.AddScoped<IEventPublisher, ServiceProviderEventPublisher>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, InvalidateCommentsCacheHandler>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, EnqueueCommentPostProcessHandler>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, BroadcastCommentRealtimeHandler>();

        //services.AddScoped<IEventHandler<CommentCreatedEvent>, IndexCommentInElasticsearchHandler>();
        services.AddScoped<IEventHandler<CommentCreatedEvent>, PublishCommentCreatedToRabbitMqHandler>();

        return services;
    }
}
