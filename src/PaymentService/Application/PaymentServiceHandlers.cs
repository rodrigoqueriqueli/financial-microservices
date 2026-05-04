using Microsoft.EntityFrameworkCore;
using PaymentService.Domain.Entities;
using PaymentService.Infrastructure.Persistence;

namespace PaymentService.Application;

public static class PaymentServiceHandlers
{
    public static async Task<IResult> CreateAsync(PaymentDbContext dbContext, CreatePaymentRequest request, CancellationToken cancellationToken)
    {
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            TransactionId = request.TransactionId,
            Status = "Pending",
            ProcessedAt = null
        };

        dbContext.Payments.Add(payment);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Results.Created($"/payments/{payment.Id}", payment);
    }

    public static async Task<IResult> GetByIdAsync(PaymentDbContext dbContext, Guid id, CancellationToken cancellationToken)
    {
        var payment = await dbContext.Payments
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (payment is null)
        {
            return Results.NotFound();
        }

        return Results.Ok(payment);
    }

    public static async Task<IResult> UpdateStatusAsync(PaymentDbContext dbContext, Guid id, UpdatePaymentStatusRequest request, CancellationToken cancellationToken)
    {
        var payment = await dbContext.Payments.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (payment is null)
        {
            return Results.NotFound();
        }

        payment.Status = request.Status;
        payment.ProcessedAt = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        return Results.Ok(payment);
    }
}

public sealed record CreatePaymentRequest(Guid TransactionId);

public sealed record UpdatePaymentStatusRequest(string Status);
