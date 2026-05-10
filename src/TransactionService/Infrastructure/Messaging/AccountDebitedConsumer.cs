using System.Text.Json;
using Contracts.Events;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using TransactionService.Infrastructure.Monitoring;
using TransactionService.Domain.Entities;
using TransactionService.Infrastructure.Persistence;

namespace TransactionService.Infrastructure.Messaging;

/// <summary>
/// Background service consumer for AccountDebitedEvent messages from RabbitMQ.
/// </summary>
/// <remarks>
/// This consumer listens to the account-debited queue, processes incoming account debit events,
/// creates corresponding Transaction entities, and publishes TransactionCreatedEvent messages.
/// 
/// The consumer supports two modes controlled by the FEATURE_RABBITMQ_TOLERANCE environment variable:
/// - Baseline (disabled): Simple fire-and-forget processing.
/// - Protected (enabled): Includes immediate retries, exponential backoff, dead-letter queue routing, and idempotency tracking.
/// </remarks>
public sealed class AccountDebitedConsumer : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly RabbitMqConnectionFactory _connectionFactory;
    private readonly ILogger<AccountDebitedConsumer> _logger;
    private IConnection? _connection;
    private IModel? _channel;

    /// <summary>
    /// Initializes a new instance of the <see cref="AccountDebitedConsumer"/> class.
    /// </summary>
    /// <param name="serviceProvider">The service provider for resolving scoped services.</param>
    /// <param name="connectionFactory">The RabbitMQ connection factory.</param>
    /// <param name="logger">The logger instance.</param>
    public AccountDebitedConsumer(IServiceProvider serviceProvider, RabbitMqConnectionFactory connectionFactory, ILogger<AccountDebitedConsumer> logger)
    {
        _serviceProvider = serviceProvider;
        _connectionFactory = connectionFactory;
        _logger = logger;
    }

    /// <summary>
    /// Executes the consumer background task.
    /// </summary>
    /// <remarks>
    /// This method establishes a connection to RabbitMQ, declares the necessary queues and exchanges,
    /// and begins consuming messages from the account-debited queue.
    /// </remarks>
    /// <param name="stoppingToken">The token to signal the service to stop.</param>
    /// <returns>A task that completes when the consumer is stopped.</returns>
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _connection = _connectionFactory.CreateConnection();
        _channel = _connection.CreateModel();

        _channel.ExchangeDeclare(RabbitMqConstants.AccountExchange, ExchangeType.Topic, durable: true);
        _channel.ExchangeDeclare(RabbitMqConstants.AccountDebitedDeadLetterExchange, ExchangeType.Direct, durable: true);

        _channel.QueueDeclare(RabbitMqConstants.AccountDebitedDeadLetterQueue, durable: true, exclusive: false, autoDelete: false);
        _channel.QueueBind(RabbitMqConstants.AccountDebitedDeadLetterQueue, RabbitMqConstants.AccountDebitedDeadLetterExchange, RabbitMqConstants.AccountDebitedDeadLetterRoutingKey);

        var queueArguments = new Dictionary<string, object>
        {
            ["x-dead-letter-exchange"] = RabbitMqConstants.AccountDebitedDeadLetterExchange,
            ["x-dead-letter-routing-key"] = RabbitMqConstants.AccountDebitedDeadLetterRoutingKey
        };

        _channel.QueueDeclare(RabbitMqConstants.AccountDebitedQueue, durable: true, exclusive: false, autoDelete: false, arguments: queueArguments);
        _channel.QueueBind(RabbitMqConstants.AccountDebitedQueue, RabbitMqConstants.AccountExchange, RabbitMqConstants.AccountDebitedRoutingKey);

        var consumer = new EventingBasicConsumer(_channel);
        consumer.Received += async (_, args) =>
        {
            var messageId = GetMessageId(args);
            var message = JsonSerializer.Deserialize<AccountDebitedEvent>(args.Body.Span);
            if (message is null)
            {
                MessagingMetrics.RecordError("account-debited");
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
                    scope.ServiceProvider.GetRequiredService<TransactionEventPublisher>());
                sw.Stop();
                MessagingMetrics.RecordSuccess("account-debited", sw.Elapsed.TotalSeconds);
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
                        MessagingMetrics.RecordRetry("account-debited");
                    }

                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    await ProcessMessageAsync(message, messageId, stoppingToken, scope =>
                        scope.ServiceProvider.GetRequiredService<TransactionEventPublisher>());
                    sw.Stop();
                    MessagingMetrics.RecordSuccess("account-debited", sw.Elapsed.TotalSeconds);

                    _logger.LogInformation(
                        "AccountDebitedEvent processed. MessageId: {MessageId}. Attempt: {Attempt}/{TotalAttempts}",
                        messageId,
                        attempt,
                        totalAttempts);

                    _channel.BasicAck(args.DeliveryTag, false);
                    return;
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    MessagingMetrics.RecordError("account-debited");
                    _logger.LogWarning(
                        ex,
                        "AccountDebitedEvent failed. MessageId: {MessageId}. Attempt: {Attempt}/{TotalAttempts}",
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
                        "AccountDebitedEvent moving to DLQ. MessageId: {MessageId}",
                        messageId);
                    MessagingMetrics.RecordDlq("account-debited");
                    _channel.BasicReject(args.DeliveryTag, requeue: false);
                    return;
                }
            }
        };

        _channel.BasicConsume(RabbitMqConstants.AccountDebitedQueue, autoAck: false, consumer: consumer);

        return Task.Delay(Timeout.Infinite, stoppingToken);
    }

    /// <summary>
    /// Disposes the RabbitMQ connection and channel resources.
    /// </summary>
    public override void Dispose()
    {
        _channel?.Dispose();
        _connection?.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// Processes an AccountDebitedEvent message asynchronously.
    /// </summary>
    /// <remarks>
    /// This method creates a new transaction, tracks it as processed (for idempotency),
    /// and publishes a TransactionCreatedEvent.
    /// </remarks>
    /// <param name="message">The account debited event message.</param>
    /// <param name="messageId">The unique identifier of the message for idempotency tracking.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="publisherResolver">A function to resolve the transaction event publisher from a service scope.</param>
    /// <returns>A task that completes when the message is processed.</returns>
    private async Task ProcessMessageAsync(
        AccountDebitedEvent message,
        string messageId,
        CancellationToken cancellationToken,
        Func<IServiceScope, TransactionEventPublisher> publisherResolver)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TransactionDbContext>();

        var alreadyProcessed = await dbContext.ProcessedMessages
            .AsNoTracking()
            .AnyAsync(x => x.MessageId == messageId, cancellationToken);

        if (alreadyProcessed)
        {
            _logger.LogInformation("AccountDebitedEvent ignored (idempotent). MessageId: {MessageId}", messageId);
            return;
        }

        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            AccountId = message.AccountId,
            Amount = message.Amount,
            Type = "Debit",
            Status = "Pending",
            CreatedAt = message.DebitedAt
        };

        dbContext.Transactions.Add(transaction);
        dbContext.ProcessedMessages.Add(new ProcessedMessage
        {
            Id = Guid.NewGuid(),
            MessageId = messageId,
            ProcessedAt = DateTimeOffset.UtcNow
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        var publisher = publisherResolver(scope);
        publisher.PublishTransactionCreated(new TransactionCreatedEvent(transaction.Id, transaction.AccountId, transaction.Amount, transaction.CreatedAt));
    }

    /// <summary>
    /// Extracts or generates a message identifier for idempotency tracking.
    /// </summary>
    /// <remarks>
    /// If the RabbitMQ message has a MessageId property, it is used.
    /// Otherwise, a SHA256 hash of the message body is computed and used.
    /// </remarks>
    /// <param name="args">The delivery event arguments.</param>
    /// <returns>A unique string identifier for the message.</returns>
    private static string GetMessageId(BasicDeliverEventArgs args)
    {
        if (!string.IsNullOrWhiteSpace(args.BasicProperties?.MessageId))
        {
            return args.BasicProperties.MessageId;
        }

        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(args.Body.ToArray()));
    }

    /// <summary>
    /// Retrieves an integer value from an environment variable, with a fallback default.
    /// </summary>
    /// <param name="name">The environment variable name.</param>
    /// <param name="defaultValue">The default value if the variable is not set or cannot be parsed.</param>
    /// <returns>The parsed integer value, or the default value.</returns>
    private static int GetIntEnvironment(string name, int defaultValue)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return int.TryParse(value, out var parsed) ? parsed : defaultValue;
    }
}
