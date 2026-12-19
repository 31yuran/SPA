using Comments.Infrastructure;
using Comments.Infrastructure.Messaging;
using Comments.Worker;

var builder = Host.CreateApplicationBuilder(args);

var elasticsearchUrl = builder.Configuration["Elasticsearch:Url"];
var rabbitMqOptions = builder.Configuration.GetSection(RabbitMqOptions.SectionName).Get<RabbitMqOptions>()
    ?? new RabbitMqOptions();

builder.Services.AddSingleton(rabbitMqOptions);
builder.Services.AddCommentSearch(elasticsearchUrl);
builder.Services.AddHostedService<CommentCreatedConsumerWorker>();

var host = builder.Build();
host.Run();
