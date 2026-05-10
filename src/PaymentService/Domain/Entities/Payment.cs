namespace PaymentService.Domain.Entities;

/// <summary>
/// Represents a payment for a transaction in the system.
/// </summary>
/// <remarks>
/// A payment record is created when a TransactionCreatedEvent is received, tracking the payment status throughout the processing pipeline.
/// </remarks>
public sealed class Payment
{
    /// <summary>
    /// Gets or sets the unique identifier for this payment.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the associated transaction.
    /// </summary>
    public Guid TransactionId { get; set; }

    /// <summary>
    /// Gets or sets the current status of the payment (e.g., "Pending", "Processed", "Failed").
    /// </summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the date and time when the payment was processed, or null if not yet processed.
    /// </summary>
    public DateTimeOffset? ProcessedAt { get; set; }
}
