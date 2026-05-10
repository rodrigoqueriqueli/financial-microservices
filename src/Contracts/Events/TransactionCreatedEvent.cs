namespace Contracts.Events;

/// <summary>
/// Event published when a transaction is created from an account debit.
/// </summary>
/// <remarks>
/// This event is published by TransactionService and consumed by PaymentService.
/// It signals that a payment processing is required for the associated transaction.
/// </remarks>
public sealed record TransactionCreatedEvent(
    /// <summary>Gets the unique identifier of the created transaction.</summary>
    Guid TransactionId,

    /// <summary>Gets the unique identifier of the associated account.</summary>
    Guid AccountId,

    /// <summary>Gets the amount of the transaction.</summary>
    decimal Amount,

    /// <summary>Gets the date and time of transaction creation in UTC.</summary>
    DateTimeOffset CreatedAt
);
