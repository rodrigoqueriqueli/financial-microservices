using System.Text.Json;
using Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using TransactionService.Infrastructure.Monitoring;
using TransactionService.Infrastructure.Persistence;

namespace TransactionService.Infrastructure.Messaging;

/// <summary>
/// Background service consumer for PaymentProcessedEvent messages from RabbitMQ.
/// </summary>
/// <remarks>
/// This consumer listens to the payment-processed queue, processes incoming payment processed events,
/// and updates the corresponding Transaction status to "Completed" or "Failed".
/// 
/// The consumer supports two modes controlled by the Messaging:FaultTolerance:Enabled configuration:
/// - Baseline (disabled): Simple fire-and-forget processing.
/// - Protected (enabled): Includes immediate retries, exponential backoff, dead-letter queue routing, and idempotency tracking.
/// </remarks>
public sealed class PaymentProcessedConsumer : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly RabbitMqConnectionFactory _connectionFactory;
    private readonly ILogger<PaymentProcessedConsumer> _logger;
    private readonly FaultToleranceOptions _faultTolerance;
    private IConnection? _connection;
    private IModel? _channel;

    /// <summary>
    /// Initializes a new instance of the <see cref="PaymentProcessedConsumer"/> class.
    /// </summary>
    /// <param name="serviceProvider">The service provider for resolving scoped services.</param>
    /// <param name="connectionFactory">The RabbitMQ connection factory.</param>
    /// <param name="logger">The logger instance.</param>
    /// <param name="faultToleranceOptions">The fault tolerance configuration options.</param>
    public PaymentProcessedConsumer(
        IServiceProvider serviceProvider,
        RabbitMqConnectionFactory connectionFactory,
        ILogger<PaymentProcessedConsumer> logger,
        IOptions<FaultToleranceOptions> faultToleranceOptions)
    {
        _serviceProvider = serviceProvider;
        _connectionFactory = connectionFactory;
        _logger = logger;
        _faultTolerance = faultToleranceOptions.Value;
    }

    /// <summary>
    /// Executes the consumer background task.
    /// </summary>
    /// <remarks>
    /// This method establishes a connection to RabbitMQ, declares the necessary queues and exchanges,
    /// and begins consuming messages from the payment-processed queue.
    /// </remarks>
    /// <param name="stoppingToken">The token to signal the service to stop.</param>
    /// <returns>A task that completes when the consumer is stopped.</returns>
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _connection = _connectionFactory.CreateConnection();
        _channel = _connection.CreateModel();

        _channel.ExchangeDeclare(RabbitMqConstants.PaymentExchange, ExchangeType.Topic, durable: true);
        _channel.ExchangeDeclare(RabbitMqConstants.PaymentProcessedDeadLetterExchange, ExchangeType.Direct, durable: true);

        _channel.QueueDeclare(RabbitMqConstants.PaymentProcessedDeadLetterQueue, durable: true, exclusive: false, autoDelete: false);
        _channel.QueueBind(RabbitMqConstants.PaymentProcessedDeadLetterQueue, RabbitMqConstants.PaymentProcessedDeadLetterExchange, RabbitMqConstants.PaymentProcessedDeadLetterRoutingKey);

        var queueArguments = new Dictionary<string, object>
        {
            ["x-dead-letter-exchange"] = RabbitMqConstants.PaymentProcessedDeadLetterExchange,
            ["x-dead-letter-routing-key"] = RabbitMqConstants.PaymentProcessedDeadLetterRoutingKey
        };

        _channel.QueueDeclare(RabbitMqConstants.PaymentProcessedQueue, durable: true, exclusive: false, autoDelete: false, arguments: queueArguments);
        _channel.QueueBind(RabbitMqConstants.PaymentProcessedQueue, RabbitMqConstants.PaymentExchange, RabbitMqConstants.PaymentProcessedRoutingKey);

        var consumer = new EventingBasicConsumer(_channel);
        consumer.Received += async (_, args) =>
        {
            var messageId = GetMessageId(args);
            var message = JsonSerializer.Deserialize<PaymentProcessedEvent>(args.Body.Span);
            if (message is null)
            {
                MessagingMetrics.RecordError("payment-processed");
                _channel.BasicAck(args.DeliveryTag, false);
                return;
            }

            if (!_faultTolerance.Enabled)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                await ProcessMessageAsync(message, messageId, stoppingToken);
                sw.Stop();
                MessagingMetrics.RecordSuccess("payment-processed", sw.Elapsed.TotalSeconds);
                _channel.BasicAck(args.DeliveryTag, false);
                return;
            }

            var immediateRetries = _faultTolerance.ImmediateRetries;
            var backoffRetries = _faultTolerance.BackoffRetries;
            var backoffBaseSeconds = _faultTolerance.BackoffBaseSeconds;

            var attempt = 0;
            var totalAttempts = immediateRetries + backoffRetries + 1;
            while (attempt < totalAttempts)
            {
                try
                {
                    attempt++;
                    if (attempt > 1)
                    {
                        MessagingMetrics.RecordRetry("payment-processed");
                    }

                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    await ProcessMessageAsync(message, messageId, stoppingToken);
                    sw.Stop();
                    MessagingMetrics.RecordSuccess("payment-processed", sw.Elapsed.TotalSeconds);

                    _logger.LogInformation(
                        "PaymentProcessedEvent processed. MessageId: {MessageId}. Attempt: {Attempt}/{TotalAttempts}",
                        messageId,
                        attempt,
                        totalAttempts);

                    _channel.BasicAck(args.DeliveryTag, false);
                    return;
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    MessagingMetrics.RecordError("payment-processed");
                    _logger.LogWarning(
                        ex,
                        "PaymentProcessedEvent failed. MessageId: {MessageId}. Attempt: {Attempt}/{TotalAttempts}",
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
                        "PaymentProcessedEvent moving to DLQ. MessageId: {MessageId}",
                        messageId);
                    MessagingMetrics.RecordDlq("payment-processed");
                    _channel.BasicReject(args.DeliveryTag, requeue: false);
                    return;
                }
            }
        };

        _channel.BasicConsume(RabbitMqConstants.PaymentProcessedQueue, autoAck: false, consumer: consumer);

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
    /// Processes a PaymentProcessedEvent message asynchronously.
    /// </summary>
    /// <remarks>
    /// This method updates the transaction status based on the payment result.
    /// If the payment status is "Processed", the transaction is marked as "Completed".
    /// Otherwise, it is marked as "Failed".
    /// Idempotency is ensured by checking the ProcessedMessages table before processing.
    /// </remarks>
    /// <param name="message">The payment processed event message.</param>
    /// <param name="messageId">The unique identifier of the message for idempotency tracking.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that completes when the message is processed.</returns>
    private async Task ProcessMessageAsync(
        PaymentProcessedEvent message,
        string messageId,
        CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TransactionDbContext>();

        var alreadyProcessed = await dbContext.ProcessedMessages
            .AsNoTracking()
            .AnyAsync(x => x.MessageId == messageId, cancellationToken);

        if (alreadyProcessed)
        {
            _logger.LogInformation("PaymentProcessedEvent ignored (idempotent). MessageId: {MessageId}", messageId);
            return;
        }

        var transaction = await dbContext.Transactions
            .FirstOrDefaultAsync(t => t.Id == message.TransactionId, cancellationToken);

        if (transaction is null)
        {
            _logger.LogWarning(
                "PaymentProcessedEvent received for unknown transaction. TransactionId: {TransactionId}, MessageId: {MessageId}",
                message.TransactionId,
                messageId);
            return;
        }

        transaction.Status = message.Status == "Processed" ? "Completed" : "Failed";

        dbContext.ProcessedMessages.Add(new ProcessedMessage
        {
            Id = Guid.NewGuid(),
            MessageId = messageId,
            ProcessedAt = DateTimeOffset.UtcNow
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Transaction {TransactionId} status updated to {Status} after payment processing.",
            transaction.Id,
            transaction.Status);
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
}
