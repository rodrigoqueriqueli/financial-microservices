using Microsoft.EntityFrameworkCore;
using TransactionService.Domain.Entities;
using TransactionService.Infrastructure.Persistence;

namespace TransactionService.Application;

public static class TransactionServiceHandlers
{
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

public sealed record CreateTransactionRequest(Guid AccountId, decimal Amount, string Type);

public sealed record UpdateTransactionStatusRequest(string Status);
