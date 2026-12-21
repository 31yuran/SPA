using System.Text.Json;
using Comments.Application.Comments.Events;
using Comments.Application.Comments.Interfaces;
using Comments.Infrastructure.Messaging;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace Comments.Infrastructure.Rabbit;

public sealed class RabbitMQPublisher : IRabbitMQPublisher
{
    private readonly RabbitMqOptions _options;
    private readonly ILogger<RabbitMQPublisher> _logger;

    public RabbitMQPublisher(
        RabbitMqOptions options,
        ILogger<RabbitMQPublisher> logger)
    {
        _options = options;
        _logger = logger;
    }

    public async Task PublishCommentCreatedAsync(
        CommentCreatedEvent message,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var factory = new ConnectionFactory
            {
                HostName = _options.Host,
                Port = _options.Port,
                UserName = _options.Username,
                Password = _options.Password
            };

            await using var connection = await factory.CreateConnectionAsync(cancellationToken);
            await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

            await channel.QueueDeclareAsync(
                queue: _options.QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                cancellationToken: cancellationToken);

            var body = JsonSerializer.SerializeToUtf8Bytes(message);

            await channel.BasicPublishAsync(
                exchange: string.Empty,
                routingKey: _options.QueueName,
                body: body,
                cancellationToken: cancellationToken);

            _logger.LogInformation(
                "Published CommentCreatedEvent for comment {CommentId} to queue {QueueName}.",
                message.CommentId,
                _options.QueueName);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to publish comment {CommentId} to RabbitMQ.",
                message.CommentId);
        }
    }
}
