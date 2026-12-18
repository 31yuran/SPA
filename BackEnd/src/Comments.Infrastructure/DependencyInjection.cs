using Comments.Application.Attachments;
using Comments.Application.Captcha;
using Comments.Application.Comments.Interfaces;
using Comments.Infrastructure.Attachments;
using Comments.Infrastructure.Caching;
using Comments.Infrastructure.Captcha;
using Comments.Infrastructure.DB;
using Comments.Infrastructure.DB.Repositories;
using Comments.Infrastructure.Queue;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Comments.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        string uploadsDirectory = "uploads")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<CommentsDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsAssembly(typeof(CommentsDbContext).Assembly.FullName)));

        services.AddMemoryCache();
        services.AddSingleton<ICommentsCache, MemoryCommentsCache>();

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

    public static async Task ApplyDatabaseMigrationsAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CommentsDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);
    }
}
