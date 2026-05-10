namespace TransactionService.Domain.Entities;

/// <summary>
/// Represents a financial transaction in the system.
/// </summary>
/// <remarks>
/// A transaction records the movement of funds from an account debit operation.
/// Transactions progress through various states (Pending, Processing, Completed, Failed) as they are processed through the event pipeline.
/// </remarks>
public sealed class Transaction
{
    /// <summary>
    /// Gets or sets the unique identifier for this transaction.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the account associated with this transaction.
    /// </summary>
    public Guid AccountId { get; set; }

    /// <summary>
    /// Gets or sets the monetary amount of this transaction.
    /// </summary>
    public decimal Amount { get; set; }

    /// <summary>
    /// Gets or sets the type of transaction (e.g., "Debit", "Credit").
    /// </summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the current status of the transaction (e.g., "Pending", "Processing", "Completed", "Failed").
    /// </summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the date and time when the transaction was created in UTC.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }
}
