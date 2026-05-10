namespace AccountService.Domain.Entities;

/// <summary>
/// Represents a user account in the financial system.
/// </summary>
/// <remarks>
/// An account maintains the account holder's balance and transaction history.
/// Accounts support credit and debit operations, with debits triggering event-driven processing.
/// </remarks>
public sealed class Account
{
    /// <summary>
    /// Gets or sets the unique identifier for this account.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the account owner.
    /// </summary>
    public Guid OwnerId { get; set; }

    /// <summary>
    /// Gets or sets the current balance of the account.
    /// </summary>
    public decimal Balance { get; set; }

    /// <summary>
    /// Gets or sets the date and time when the account was created in UTC.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }
}
