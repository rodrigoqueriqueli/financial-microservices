using System.Text.Json;
using Contracts.Events;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using PaymentService.Infrastructure.Monitoring;
using PaymentService.Domain.Entities;
using PaymentService.Infrastructure.Persistence;

namespace PaymentService.Infrastructure.Messaging;

public sealed class TransactionCreatedConsumer : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly RabbitMqConnectionFactory _connectionFactory;
    private readonly ILogger<TransactionCreatedConsumer> _logger;
    private IConnection? _connection;
    private IModel? _channel;

    public TransactionCreatedConsumer(IServiceProvider serviceProvider, RabbitMqConnectionFactory connectionFactory, ILogger<TransactionCreatedConsumer> logger)
    {
        _serviceProvider = serviceProvider;
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _connection = _connectionFactory.CreateConnection();
        _channel = _connection.CreateModel();

        _channel.ExchangeDeclare(RabbitMqConstants.TransactionExchange, ExchangeType.Topic, durable: true);
        _channel.ExchangeDeclare(RabbitMqConstants.TransactionCreatedDeadLetterExchange, ExchangeType.Direct, durable: true);

        _channel.QueueDeclare(RabbitMqConstants.TransactionCreatedDeadLetterQueue, durable: true, exclusive: false, autoDelete: false);
        _channel.QueueBind(RabbitMqConstants.TransactionCreatedDeadLetterQueue, RabbitMqConstants.TransactionCreatedDeadLetterExchange, RabbitMqConstants.TransactionCreatedDeadLetterRoutingKey);

        var queueArguments = new Dictionary<string, object>
        {
            ["x-dead-letter-exchange"] = RabbitMqConstants.TransactionCreatedDeadLetterExchange,
            ["x-dead-letter-routing-key"] = RabbitMqConstants.TransactionCreatedDeadLetterRoutingKey
        };

        _channel.QueueDeclare(RabbitMqConstants.TransactionCreatedQueue, durable: true, exclusive: false, autoDelete: false, arguments: queueArguments);
        _channel.QueueBind(RabbitMqConstants.TransactionCreatedQueue, RabbitMqConstants.TransactionExchange, RabbitMqConstants.TransactionCreatedRoutingKey);

        var consumer = new EventingBasicConsumer(_channel);
        consumer.Received += async (_, args) =>
        {
            var messageId = GetMessageId(args);
            var message = JsonSerializer.Deserialize<TransactionCreatedEvent>(args.Body.Span);
            if (message is null)
            {
                MessagingMetrics.RecordError("transaction-created");
                _channel.BasicAck(args.DeliveryTag, false);
                return;
            }

            var isEnabled = string.Equals(
                Environment.GetEnvironmentVariable("FEATURE_RABBITMQ_TOLERANCE"),
                "true",
                StringComparison.OrdinalIgnoreCase);

            if (!isEnabled)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                await ProcessMessageAsync(message, messageId, stoppingToken, scope =>
                    scope.ServiceProvider.GetRequiredService<PaymentEventPublisher>());
                sw.Stop();
                MessagingMetrics.RecordSuccess("transaction-created", sw.Elapsed.TotalSeconds);
                _channel.BasicAck(args.DeliveryTag, false);
                return;
            }

            var immediateRetries = GetIntEnvironment("RABBITMQ_IMMEDIATE_RETRIES", 2);
            var backoffRetries = GetIntEnvironment("RABBITMQ_BACKOFF_RETRIES", 4);
            var backoffBaseSeconds = GetIntEnvironment("RABBITMQ_BACKOFF_BASE_SECONDS", 1);

            var attempt = 0;
            var totalAttempts = immediateRetries + backoffRetries + 1;
            while (attempt < totalAttempts)
            {
                try
                {
                    attempt++;
                    if (attempt > 1)
                    {
                        MessagingMetrics.RecordRetry("transaction-created");
                    }

                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    await ProcessMessageAsync(message, messageId, stoppingToken, scope =>
                        scope.ServiceProvider.GetRequiredService<PaymentEventPublisher>());
                    sw.Stop();
                    MessagingMetrics.RecordSuccess("transaction-created", sw.Elapsed.TotalSeconds);

                    _logger.LogInformation(
                        "TransactionCreatedEvent processed. MessageId: {MessageId}. Attempt: {Attempt}/{TotalAttempts}",
                        messageId,
                        attempt,
                        totalAttempts);

                    _channel.BasicAck(args.DeliveryTag, false);
                    return;
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    MessagingMetrics.RecordError("transaction-created");
                    _logger.LogWarning(
                        ex,
                        "TransactionCreatedEvent failed. MessageId: {MessageId}. Attempt: {Attempt}/{TotalAttempts}",
                        messageId,
                        attempt,
                        totalAttempts);

                    if (attempt <= immediateRetries)
                    {
                        continue;
                    }

                    var backoffAttempt = attempt - immediateRetries;
                    if (backoffAttempt <= backoffRetries)
                    {
                        var delaySeconds = backoffBaseSeconds * Math.Pow(2, backoffAttempt - 1);
                        await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
                        continue;
                    }

                    _logger.LogWarning(
                        "TransactionCreatedEvent moving to DLQ. MessageId: {MessageId}",
                        messageId);
                    MessagingMetrics.RecordDlq("transaction-created");
                    _channel.BasicReject(args.DeliveryTag, requeue: false);
                    return;
                }
            }
        };

        _channel.BasicConsume(RabbitMqConstants.TransactionCreatedQueue, autoAck: false, consumer: consumer);

        return Task.Delay(Timeout.Infinite, stoppingToken);
    }

    public override void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
        base.Dispose();
    }

    private async Task ProcessMessageAsync(
        TransactionCreatedEvent message,
        string messageId,
        CancellationToken cancellationToken,
        Func<IServiceScope, PaymentEventPublisher> publisherResolver)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();

        var alreadyProcessed = await dbContext.ProcessedMessages
            .AsNoTracking()
            .AnyAsync(x => x.MessageId == messageId, cancellationToken);

        if (alreadyProcessed)
        {
            _logger.LogInformation("TransactionCreatedEvent ignored (idempotent). MessageId: {MessageId}", messageId);
            return;
        }

        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            TransactionId = message.TransactionId,
            Status = "Processed",
            ProcessedAt = DateTimeOffset.UtcNow
        };

        dbContext.Payments.Add(payment);
        dbContext.ProcessedMessages.Add(new ProcessedMessage
        {
            Id = Guid.NewGuid(),
            MessageId = messageId,
            ProcessedAt = DateTimeOffset.UtcNow
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        var publisher = publisherResolver(scope);
        publisher.PublishPaymentProcessed(new PaymentProcessedEvent(payment.Id, payment.TransactionId, payment.Status, payment.ProcessedAt ?? DateTimeOffset.UtcNow));
    }

    private static string GetMessageId(BasicDeliverEventArgs args)
    {
        if (!string.IsNullOrWhiteSpace(args.BasicProperties?.MessageId))
        {
            return args.BasicProperties.MessageId;
        }

        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(args.Body.ToArray()));
    }

    private static int GetIntEnvironment(string name, int defaultValue)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return int.TryParse(value, out var parsed) ? parsed : defaultValue;
    }
}
