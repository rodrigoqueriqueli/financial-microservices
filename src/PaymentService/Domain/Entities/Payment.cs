namespace PaymentService.Domain.Entities;

public sealed class Payment
{
    public Guid Id { get; set; }
    public Guid TransactionId { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTimeOffset? ProcessedAt { get; set; }
}
