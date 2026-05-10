namespace PaymentService.Infrastructure.Messaging;

/// <summary>
/// Constants for RabbitMQ exchange, queue, and routing key names used in PaymentService.
/// </summary>
/// <remarks>
/// These constants ensure consistent naming across the message publishing and consumption layers.
/// PaymentService acts as a consumer for TransactionCreatedEvent messages and a publisher for PaymentProcessedEvent messages.
/// </remarks>
public static class RabbitMqConstants
{
    /// <summary>
    /// The name of the RabbitMQ exchange for transaction-related events.
    /// </summary>
    public const string TransactionExchange = "transactions.exchange";

    /// <summary>
    /// The name of the RabbitMQ exchange for payment-related events.
    /// </summary>
    public const string PaymentExchange = "payments.exchange";

    /// <summary>
    /// The name of the queue for consuming transaction created events.
    /// </summary>
    public const string TransactionCreatedQueue = "payment-service.transaction-created";

    /// <summary>
    /// The routing key for transaction created events.
    /// </summary>
    public const string TransactionCreatedRoutingKey = "transaction.created";

    /// <summary>
    /// The routing key for payment processed events.
    /// </summary>
    public const string PaymentProcessedRoutingKey = "payment.processed";

    /// <summary>
    /// The name of the dead-letter exchange for transaction created events.
    /// </summary>
    public const string TransactionCreatedDeadLetterExchange = "payment-service.dlx";

    /// <summary>
    /// The name of the dead-letter queue for transaction created events.
    /// </summary>
    public const string TransactionCreatedDeadLetterQueue = "payment-service.transaction-created.dlq";

    /// <summary>
    /// The routing key for transaction created dead-letter messages.
    /// </summary>
    public const string TransactionCreatedDeadLetterRoutingKey = "transaction.created.dlq";
}
