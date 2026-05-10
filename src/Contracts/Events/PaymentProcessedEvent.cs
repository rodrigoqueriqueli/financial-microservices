namespace Contracts.Events;

/// <summary>
/// Event published when a payment is processed for a transaction.
/// </summary>
/// <remarks>
/// This event is published by PaymentService to signal completion of payment processing.
/// It represents the final step in the event-driven workflow for account debits.
/// </remarks>
public sealed record PaymentProcessedEvent(
    /// <summary>Gets the unique identifier of the processed payment.</summary>
    Guid PaymentId,

    /// <summary>Gets the unique identifier of the associated transaction.</summary>
    Guid TransactionId,

    /// <summary>Gets the status of the payment (e.g., "Processed", "Failed").</summary>
    string Status,

    /// <summary>Gets the date and time of payment processing in UTC.</summary>
    DateTimeOffset ProcessedAt
);
