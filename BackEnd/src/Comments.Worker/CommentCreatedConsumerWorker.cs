using System.Text.Json;
using Comments.Application.Comments.Events;
using Comments.Application.Comments.Interfaces;
using Comments.Infrastructure.Messaging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Comments.Worker;

public sealed class CommentCreatedConsumerWorker : BackgroundService
{
    private readonly RabbitMqOptions _options;
    private readonly ICommentSearchService _searchService;
    private readonly ILogger<CommentCreatedConsumerWorker> _logger;

    public CommentCreatedConsumerWorker(
        RabbitMqOptions options,
        ICommentSearchService searchService,
        ILogger<CommentCreatedConsumerWorker> logger)
    {
        _options = options;
        _searchService = searchService;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            HostName = _options.Host,
            Port = _options.Port,
            UserName = _options.Username,
            Password = _options.Password,
            AutomaticRecoveryEnabled = true
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: _options.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var evt = JsonSerializer.Deserialize<CommentCreatedEvent>(ea.Body.Span);
                if (evt is null)
                {
                    await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, stoppingToken);
                    return;
                }

                await _searchService.IndexAsync(
                    evt.CommentId,
                    evt.ParentId,
                    evt.RootId,
                    evt.AuthorUserName,
                    evt.AuthorEmail,
                    evt.SanitizedHtml,
                    evt.CreatedAt,
                    stoppingToken);

                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, stoppingToken);

                _logger.LogInformation(
                    "Indexed comment {CommentId} in Elasticsearch.",
                    evt.CommentId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process RabbitMQ message {DeliveryTag}.", ea.DeliveryTag);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: _options.QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation(
            "Comments.Worker listening queue {QueueName} on {Host}:{Port}.",
            _options.QueueName,
            _options.Host,
            _options.Port);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
