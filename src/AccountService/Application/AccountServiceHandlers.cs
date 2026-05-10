using AccountService.Domain.Entities;
using AccountService.Infrastructure.Messaging;
using AccountService.Infrastructure.Persistence;
using Contracts.Events;
using Microsoft.EntityFrameworkCore;

namespace AccountService.Application;

/// <summary>
/// HTTP request and response handlers for account operations.
/// </summary>
public static class AccountServiceHandlers
{
    /// <summary>
    /// Creates a new account with the specified owner and initial balance.
    /// </summary>
    /// <param name="dbContext">The account database context.</param>
    /// <param name="request">The account creation request containing owner ID and initial balance.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A 201 Created response containing the newly created account, or an error response.</returns>
    public static async Task<IResult> CreateAsync(AccountDbContext dbContext, CreateAccountRequest request, CancellationToken cancellationToken)
    {
        var account = new Account
        {
            Id = Guid.NewGuid(),
            OwnerId = request.OwnerId,
            Balance = request.InitialBalance,
            CreatedAt = DateTimeOffset.UtcNow
        };

        dbContext.Accounts.Add(account);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Results.Created($"/accounts/{account.Id}", account);
    }

    /// <summary>
    /// Retrieves the balance of a specific account.
    /// </summary>
    /// <param name="dbContext">The account database context.</param>
    /// <param name="id">The account ID to retrieve the balance for.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A 200 OK response containing the account ID and balance, or a 404 Not Found if the account does not exist.</returns>
    public static async Task<IResult> GetBalanceAsync(AccountDbContext dbContext, Guid id, CancellationToken cancellationToken)
    {
        var account = await dbContext.Accounts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (account is null)
        {
            return Results.NotFound();
        }

        return Results.Ok(new { account.Id, account.Balance });
    }

    /// <summary>
    /// Credits an account with the specified amount.
    /// </summary>
    /// <param name="dbContext">The account database context.</param>
    /// <param name="id">The account ID to credit.</param>
    /// <param name="request">The credit request containing the amount.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A 200 OK response with the updated account ID and balance, or an error response (400 Bad Request or 404 Not Found).</returns>
    public static async Task<IResult> CreditAsync(AccountDbContext dbContext, Guid id, AmountRequest request, CancellationToken cancellationToken)
    {
        if (request.Amount <= 0)
        {
            return Results.BadRequest(new { Message = "Amount must be greater than zero." });
        }

        var account = await dbContext.Accounts.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (account is null)
        {
            return Results.NotFound();
        }

        account.Balance += request.Amount;
        await dbContext.SaveChangesAsync(cancellationToken);

        return Results.Ok(new { account.Id, account.Balance });
    }

    /// <summary>
    /// Debits an account with the specified amount and publishes an AccountDebitedEvent.
    /// </summary>
    /// <remarks>
    /// This operation performs the following steps:
    /// 1. Validates that the amount is greater than zero.
    /// 2. Verifies that the account exists and has sufficient balance.
    /// 3. Decrements the account balance.
    /// 4. Publishes an AccountDebitedEvent to trigger downstream transaction processing.
    /// 5. Records timing metrics for observability.
    /// </remarks>
    /// <param name="dbContext">The account database context.</param>
    /// <param name="id">The account ID to debit.</param>
    /// <param name="request">The debit request containing the amount.</param>
    /// <param name="publisher">The event publisher for publishing the debit event.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A 200 OK response with the updated account ID and balance, or an error response (400 Bad Request or 404 Not Found).</returns>
    public static async Task<IResult> DebitAsync(AccountDbContext dbContext, Guid id, AmountRequest request, AccountEventPublisher publisher, CancellationToken cancellationToken)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        if (request.Amount <= 0)
        {
            AccountService.Infrastructure.Monitoring.MessagingMetrics.RecordError("account-debited");
            return Results.BadRequest(new { Message = "Amount must be greater than zero." });
        }

        var account = await dbContext.Accounts.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (account is null)
        {
            AccountService.Infrastructure.Monitoring.MessagingMetrics.RecordError("account-debited");
            return Results.NotFound();
        }

        if (account.Balance < request.Amount)
        {
            AccountService.Infrastructure.Monitoring.MessagingMetrics.RecordError("account-debited");
            return Results.BadRequest(new { Message = "Insufficient balance." });
        }

        account.Balance -= request.Amount;
        await dbContext.SaveChangesAsync(cancellationToken);

        publisher.PublishAccountDebited(new AccountDebitedEvent(account.Id, request.Amount, DateTimeOffset.UtcNow));

        sw.Stop();
        AccountService.Infrastructure.Monitoring.MessagingMetrics.RecordSuccess("account-debited", sw.Elapsed.TotalSeconds);

        return Results.Ok(new { account.Id, account.Balance });
    }
}

/// <summary>
/// Represents a request to create a new account.
/// </summary>
/// <param name="OwnerId">The unique identifier of the account owner.</param>
/// <param name="InitialBalance">The initial balance for the new account.</param>
public sealed record CreateAccountRequest(Guid OwnerId, decimal InitialBalance);

/// <summary>
/// Represents a request containing a monetary amount for credit or debit operations.
/// </summary>
/// <param name="Amount">The amount for the operation.</param>
public sealed record AmountRequest(decimal Amount);
