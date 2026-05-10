namespace TransactionService.Infrastructure.Messaging;

/// <summary>
/// Constants for RabbitMQ exchange, queue, and routing key names used in TransactionService.
/// </summary>
/// <remarks>
/// These constants ensure consistent naming across the message publishing and consumption layers.
/// TransactionService acts as a consumer for AccountDebitedEvent messages and a publisher for TransactionCreatedEvent messages.
/// </remarks>
public static class RabbitMqConstants
{
    /// <summary>
    /// The name of the RabbitMQ exchange for account-related events.
    /// </summary>
    public const string AccountExchange = "accounts.exchange";

    /// <summary>
    /// The name of the RabbitMQ exchange for transaction-related events.
    /// </summary>
    public const string TransactionExchange = "transactions.exchange";

    /// <summary>
    /// The name of the queue for consuming account debited events.
    /// </summary>
    public const string AccountDebitedQueue = "transaction-service.account-debited";

    /// <summary>
    /// The routing key for account debited events.
    /// </summary>
    public const string AccountDebitedRoutingKey = "account.debited";

    /// <summary>
    /// The routing key for transaction created events.
    /// </summary>
    public const string TransactionCreatedRoutingKey = "transaction.created";

    /// <summary>
    /// The name of the dead-letter exchange for account debited events.
    /// </summary>
    public const string AccountDebitedDeadLetterExchange = "transaction-service.dlx";

    /// <summary>
    /// The name of the dead-letter queue for account debited events.
    /// </summary>
    public const string AccountDebitedDeadLetterQueue = "transaction-service.account-debited.dlq";

    /// <summary>
    /// The routing key for account debited dead-letter messages.
    /// </summary>
    public const string AccountDebitedDeadLetterRoutingKey = "account.debited.dlq";
}
