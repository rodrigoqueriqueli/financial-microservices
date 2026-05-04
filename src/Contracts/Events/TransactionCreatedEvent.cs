namespace Contracts.Events;

public sealed record TransactionCreatedEvent(Guid TransactionId, Guid AccountId, decimal Amount, DateTimeOffset CreatedAt);
