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
        RabbitMqOptions? rabbitMqOptions = null,
        string? blobConnectionString = null,
        string? blobContainerName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<CommentsDbContext>(options =>
            options.UseNpgsql(connectionString));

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
            services.AddSingleton<IRabbitMQPublisher, RabbitMQPublisher>();
        }
        else
        {
            services.AddSingleton<IRabbitMQPublisher, NoOpRabbitMQPublisher>();
        }

        services.AddSingleton<ICaptchaService, ImageSharpCaptchaService>();
        services.AddSingleton<IImageAttachmentProcessor, ImageAttachmentProcessor>();
        services.AddSingleton<ITextAttachmentProcessor, TextAttachmentProcessor>();
        if (!string.IsNullOrWhiteSpace(blobConnectionString))
        {
            var containerName = string.IsNullOrWhiteSpace(blobContainerName)
                ? "attachments"
                : blobContainerName.Trim();

            services.AddSingleton<IAttachmentStorage>(_ =>
                new AzureBlobAttachmentStorage(blobConnectionString, containerName));
        }
        else
        {
            services.AddSingleton<IAttachmentStorage>(_ =>
                new LocalDiskAttachmentStorage(uploadsDirectory));
        }
        services.AddScoped<ICommentRepository, EfCommentRepository>();

        services.AddSingleton<ICommentPostProcessQueue, CommentPostProcessQueue>();
        services.AddHostedService<CommentPostProcessWorker>();


        return services;
    }

    public static IServiceCollection AddCommentSearch( this IServiceCollection services, string? elasticsearchUrl = null)
    {
        if (!string.IsNullOrWhiteSpace(elasticsearchUrl))
        {
            services.AddHttpClient<ICommentSearchService, CommentSearchService>(client =>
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

    public static async Task EnsureDatabaseCreatedAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CommentsDbContext>();

        //await dbContext.Database.EnsureDeletedAsync();

        await dbContext.Database.EnsureCreatedAsync(cancellationToken);
    }
}
