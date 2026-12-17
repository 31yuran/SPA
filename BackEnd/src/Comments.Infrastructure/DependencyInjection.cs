using Comments.Application.Attachments;
using Comments.Application.Captcha;
using Comments.Infrastructure.Attachments;
using Comments.Infrastructure.Captcha;
using Comments.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Comments.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<CommentsDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsAssembly(typeof(CommentsDbContext).Assembly.FullName)));

        services.AddMemoryCache();
        services.AddSingleton<ICaptchaService, ImageSharpCaptchaService>();
        services.AddSingleton<IImageAttachmentProcessor, ImageAttachmentProcessor>();
        services.AddSingleton<ITextAttachmentProcessor, TextAttachmentProcessor>();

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
