using Comments.Application.Attachments;
using Comments.Application.Captcha;
using Comments.Application.Comments.Interfaces;
using Comments.Infrastructure.Attachments;
using Comments.Infrastructure.Caching;
using Comments.Infrastructure.Captcha;
using Comments.Infrastructure.DB;
using Comments.Infrastructure.DB.Repositories;
using Comments.Infrastructure.Messaging;
using Comments.Infrastructure.Queue;
using Comments.Infrastructure.Rabbit;
using Comments.Infrastructure.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace Comments.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        string uploadsDirectory = "uploads",
        string? redisConnectionString = null,
        string? elasticsearchUrl = null,
        RabbitMqOptions? rabbitMqOptions = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<CommentsDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsAssembly(typeof(CommentsDbContext).Assembly.FullName)));

        services.AddMemoryCache();
        if (!string.IsNullOrWhiteSpace(redisConnectionString))
        {
            services.AddSingleton<IConnectionMultiplexer>(_ =>
                ConnectionMultiplexer.Connect(redisConnectionString));

            services.AddSingleton<ICommentsCache, RedisCommentsCache>();
            services.AddSingleton<ICaptchaStore, RedisCaptchaStore>();
        }
        else
        {
            services.AddSingleton<ICommentsCache, MemoryCommentsCache>();
            services.AddSingleton<ICaptchaStore, MemoryCaptchaStore>();
        }

        services.AddCommentSearch(elasticsearchUrl);

        if (rabbitMqOptions is not null && !string.IsNullOrWhiteSpace(rabbitMqOptions.Host))
        {
            services.AddSingleton(rabbitMqOptions);
            services.AddSingleton<ICommentMessagePublisher, RabbitMqCommentPublisher>();
        }
        else
        {
            services.AddSingleton<ICommentMessagePublisher, NoOpCommentMessagePublisher>();
        }

        //if (!string.IsNullOrWhiteSpace(elasticsearchUrl))
        //{
        //    services.AddHttpClient<ICommentSearchService, ElasticsearchCommentSearchService>(client =>
        //    {
        //        client.BaseAddress = new Uri(elasticsearchUrl);
        //        client.Timeout = TimeSpan.FromSeconds(5);
        //    });
        //}
        //else
        //{
        //    services.AddSingleton<ICommentSearchService, NoOpCommentSearchService>();
        //}

        services.AddSingleton<ICaptchaService, ImageSharpCaptchaService>();
        services.AddSingleton<IImageAttachmentProcessor, ImageAttachmentProcessor>();
        services.AddSingleton<ITextAttachmentProcessor, TextAttachmentProcessor>();
        services.AddSingleton<IAttachmentStorage>(_ => new LocalDiskAttachmentStorage(uploadsDirectory));
        services.AddScoped<ICommentRepository, EfCommentRepository>();

        services.AddSingleton<ICommentPostProcessQueue, ChannelCommentPostProcessQueue>();
        services.AddScoped<IParentReplyNotifier, ParentReplyNotifier>();
        services.AddHostedService<CommentPostProcessWorker>();


        return services;
    }

    public static IServiceCollection AddCommentSearch(
        this IServiceCollection services,
        string? elasticsearchUrl = null)
    {
        if (!string.IsNullOrWhiteSpace(elasticsearchUrl))
        {
            services.AddHttpClient<ICommentSearchService, ElasticsearchCommentSearchService>(client =>
            {
                client.BaseAddress = new Uri(elasticsearchUrl);
                client.Timeout = TimeSpan.FromSeconds(5);
            });
        }
        else
        {
            services.AddSingleton<ICommentSearchService, NoOpCommentSearchService>();
        }

        return services;
    }

    public static async Task ApplyDatabaseMigrationsAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CommentsDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);
    }
}
