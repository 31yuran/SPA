using Comments.Api.GraphQL;
using Comments.Api.Hubs;
using Comments.Api.Infrastructure;
using Comments.Application;
using Comments.Application.Comments.Interfaces;
using Comments.Infrastructure;
using Comments.Infrastructure.Messaging;
using Microsoft.AspNetCore.HttpOverrides;
using System.Text.Json.Serialization;

const string FrontendCorsPolicy = "FrontendCors";

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

var redisConnectionString = builder.Configuration.GetConnectionString("Redis");
var elasticsearchUrl = builder.Configuration["Elasticsearch:Url"];
var rabbitMqOptions = builder.Configuration.GetSection(RabbitMqOptions.SectionName).Get<RabbitMqOptions>();
var uploadsPath = builder.Configuration["Storage:UploadsPath"] ?? "uploads";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(connectionString, uploadsPath, redisConnectionString, elasticsearchUrl, rabbitMqOptions);

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSignalR();
builder.Services.AddScoped<ICommentRealtimeNotifier, SignalRCommentRealtimeNotifier>();
builder.Services.AddCommentsGraphQL();

builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCorsPolicy, policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        }
    });
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseForwardedHeaders();

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

    var isDevToolUi = app.Environment.IsDevelopment() &&
        (context.Request.Path.StartsWithSegments("/swagger") ||
         context.Request.Path.StartsWithSegments("/graphql"));
    if (!isDevToolUi)
    {
        headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
    }

    await next();
});

app.UseCors(FrontendCorsPolicy);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Database:AutoMigrate"))
{
    await app.Services.ApplyDatabaseMigrationsAsync();
}

app.MapControllers();
app.MapGet("/", () => "Comments API");
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapHub<CommentsHub>("/hubs/comments");
app.MapGraphQL("/graphql");

app.Run();
