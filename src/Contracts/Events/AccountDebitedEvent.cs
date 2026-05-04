namespace Contracts.Events;

public sealed record AccountDebitedEvent(Guid AccountId, decimal Amount, DateTimeOffset DebitedAt);
