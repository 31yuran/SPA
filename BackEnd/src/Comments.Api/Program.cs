using Comments.Application;
using Comments.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
var uploadsPath = builder.Configuration["Storage:UploadsPath"] ?? "uploads";

builder.Services.AddApplication();
builder.Services.AddInfrastructure(connectionString, uploadsPath);

var app = builder.Build();

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
    await next();
});

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Database:AutoMigrate"))
{
    await app.Services.ApplyDatabaseMigrationsAsync();
}

app.MapGet("/", () => "Comments API");
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();
