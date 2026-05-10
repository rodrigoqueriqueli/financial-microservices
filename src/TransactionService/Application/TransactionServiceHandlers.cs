using Microsoft.EntityFrameworkCore;
using TransactionService.Domain.Entities;
using TransactionService.Infrastructure.Persistence;

namespace TransactionService.Application;

/// <summary>
/// HTTP request and response handlers for transaction operations.
/// </summary>
public static class TransactionServiceHandlers
{
    /// <summary>
    /// Creates a new transaction with the specified account, amount, and type.
    /// </summary>
    /// <param name="dbContext">The transaction database context.</param>
    /// <param name="request">The transaction creation request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A 201 Created response containing the newly created transaction, or an error response.</returns>
    public static async Task<IResult> CreateAsync(TransactionDbContext dbContext, CreateTransactionRequest request, CancellationToken cancellationToken)
    {
        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            AccountId = request.AccountId,
            Amount = request.Amount,
            Type = request.Type,
            Status = "Pending",
            CreatedAt = DateTimeOffset.UtcNow
        };

        dbContext.Transactions.Add(transaction);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Results.Created($"/transactions/{transaction.Id}", transaction);
    }

    /// <summary>
    /// Retrieves a specific transaction by its identifier.
    /// </summary>
    /// <param name="dbContext">The transaction database context.</param>
    /// <param name="id">The transaction ID to retrieve.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A 200 OK response containing the transaction, or a 404 Not Found if the transaction does not exist.</returns>
    public static async Task<IResult> GetByIdAsync(TransactionDbContext dbContext, Guid id, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.Transactions
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (transaction is null)
        {
            return Results.NotFound();
        }

        return Results.Ok(transaction);
    }

    /// <summary>
    /// Updates the status of an existing transaction.
    /// </summary>
    /// <param name="dbContext">The transaction database context.</param>
    /// <param name="id">The transaction ID to update.</param>
    /// <param name="request">The update request containing the new status.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A 200 OK response with the updated transaction, or a 404 Not Found if the transaction does not exist.</returns>
    public static async Task<IResult> UpdateStatusAsync(TransactionDbContext dbContext, Guid id, UpdateTransactionStatusRequest request, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.Transactions.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (transaction is null)
        {
            return Results.NotFound();
        }

        transaction.Status = request.Status;
        await dbContext.SaveChangesAsync(cancellationToken);

        return Results.Ok(transaction);
    }
}

/// <summary>
/// Represents a request to create a new transaction.
/// </summary>
/// <param name="AccountId">The unique identifier of the account for the transaction.</param>
/// <param name="Amount">The monetary amount of the transaction.</param>
/// <param name="Type">The type of the transaction (e.g., "Debit", "Credit").</param>
public sealed record CreateTransactionRequest(Guid AccountId, decimal Amount, string Type);

/// <summary>
/// Represents a request to update the status of a transaction.
/// </summary>
/// <param name="Status">The new status for the transaction.</param>
public sealed record UpdateTransactionStatusRequest(string Status);
