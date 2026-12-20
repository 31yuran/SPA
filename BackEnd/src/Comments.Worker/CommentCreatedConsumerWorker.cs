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
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CommentCreatedConsumerWorker> _logger;

    public CommentCreatedConsumerWorker(
        RabbitMqOptions options,
        IServiceScopeFactory scopeFactory,
        ILogger<CommentCreatedConsumerWorker> logger)
    {
        _options = options;
        _scopeFactory = scopeFactory;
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

        while (!stoppingToken.IsCancellationRequested)
        {
            IConnection? connection = null;
            IChannel? channel = null;

            try
            {
                connection = await factory.CreateConnectionAsync(stoppingToken);
                channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

                await channel.QueueDeclareAsync(
                    queue: _options.QueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null,
                    cancellationToken: stoppingToken);

                await channel.BasicQosAsync(
                    prefetchSize: 0,
                    prefetchCount: 1,
                    global: false,
                    cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    await HandleMessageAsync(channel, ea, stoppingToken);
                };

                await channel.BasicConsumeAsync(
                    queue: _options.QueueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                _logger.LogInformation(
                    "Comments.Worker connected to RabbitMQ {Host}:{Port}, listening queue {QueueName}.",
                    _options.Host,
                    _options.Port,
                    _options.QueueName);

                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "RabbitMQ connection error on {Host}:{Port}. Retrying in 5 seconds...",
                    _options.Host,
                    _options.Port);

                await SafeDisposeAsync(channel, connection);

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
            finally
            {
                await SafeDisposeAsync(channel, connection);
            }
        }
    }

    private async Task HandleMessageAsync(
        IChannel channel,
        BasicDeliverEventArgs ea,
        CancellationToken stoppingToken)
    {
        try
        {
            var evt = JsonSerializer.Deserialize<CommentCreatedEvent>(ea.Body.Span);
            if (evt is null)
            {
                _logger.LogWarning("Received invalid JSON payload (deliveryTag {DeliveryTag}). Dropping message.", ea.DeliveryTag);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, stoppingToken);
                return;
            }

            await using var scope = _scopeFactory.CreateAsyncScope();
            var searchService = scope.ServiceProvider.GetRequiredService<ICommentSearchService>();

            await searchService.IndexAsync(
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
                "Indexed comment {CommentId} in Elasticsearch (deliveryTag {DeliveryTag}).",
                evt.CommentId,
                ea.DeliveryTag);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // При остановке воркера неподтверждённое сообщение автоматически вернётся в Ready.
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to process message {DeliveryTag}. Requeuing after delay...",
                ea.DeliveryTag);

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
            }
            catch (Exception nackEx)
            {
                _logger.LogDebug(nackEx, "Failed to nack message {DeliveryTag} during shutdown.", ea.DeliveryTag);
            }
        }
    }

    private static async Task SafeDisposeAsync(IChannel? channel, IConnection? connection)
    {
        if (channel is not null)
        {
            try
            {
                await channel.DisposeAsync();
            }
            catch
            {
            }
        }

        if (connection is not null)
        {
            try
            {
                await connection.DisposeAsync();
            }
            catch
            {
            }
        }
    }
}
