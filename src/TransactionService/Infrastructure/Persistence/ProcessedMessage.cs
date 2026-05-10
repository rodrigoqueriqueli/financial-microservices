namespace TransactionService.Infrastructure.Persistence;

/// <summary>
/// Represents a processed message for idempotency tracking in TransactionService.
/// </summary>
/// <remarks>
/// This entity tracks which messages have been processed to prevent duplicate processing of the same event.
/// It is used in conjunction with the message ID from RabbitMQ to ensure exactly-once processing semantics.
/// </remarks>
public sealed class ProcessedMessage
{
    /// <summary>
    /// Gets or sets the unique identifier for this processed message record.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the message ID from the RabbitMQ message.
    /// </summary>
    /// <remarks>
    /// This is typically the MessageId property from RabbitMQ basic properties, or a hash of the message body.
    /// A unique index is enforced on this property to prevent duplicate tracking.
    /// </remarks>
    public string MessageId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the date and time when the message was marked as processed in UTC.
    /// </summary>
    public DateTimeOffset ProcessedAt { get; set; }
}
