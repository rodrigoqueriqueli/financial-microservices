namespace Contracts.Events;

/// <summary>
/// Event published when an account debit is approved.
/// </summary>
/// <remarks>
/// This event is published by AccountService and consumed by TransactionService.
/// It triggers the creation of a transaction record in the receiving service.
/// </remarks>
public sealed record AccountDebitedEvent(
    /// <summary>Gets the unique identifier of the debited account.</summary>
    Guid AccountId,

    /// <summary>Gets the amount of the debit.</summary>
    decimal Amount,

    /// <summary>Gets the date and time of the debit in UTC.</summary>
    DateTimeOffset DebitedAt
);
