using Comments.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

builder.Services.AddInfrastructure(connectionString);

var app = builder.Build();

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Database:AutoMigrate"))
{
    await app.Services.ApplyDatabaseMigrationsAsync();
}

app.MapGet("/", () => "Comments API");
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.Run();
