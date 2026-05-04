namespace Contracts.Events;

public sealed record PaymentProcessedEvent(Guid PaymentId, Guid TransactionId, string Status, DateTimeOffset ProcessedAt);
