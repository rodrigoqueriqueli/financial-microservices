using AccountService.Domain.Entities;
using AccountService.Infrastructure.Messaging;
using AccountService.Infrastructure.Persistence;
using Contracts.Events;
using Microsoft.EntityFrameworkCore;

namespace AccountService.Application;

public static class AccountServiceHandlers
{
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

public sealed record CreateAccountRequest(Guid OwnerId, decimal InitialBalance);

public sealed record AmountRequest(decimal Amount);
