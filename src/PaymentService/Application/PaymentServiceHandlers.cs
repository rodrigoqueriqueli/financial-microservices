using Microsoft.EntityFrameworkCore;
using PaymentService.Domain.Entities;
using PaymentService.Infrastructure.Persistence;

namespace PaymentService.Application;

/// <summary>
/// HTTP request and response handlers for payment operations.
/// </summary>
public static class PaymentServiceHandlers
{
    /// <summary>
    /// Creates a new payment for the specified transaction.
    /// </summary>
    /// <param name="dbContext">The payment database context.</param>
    /// <param name="request">The payment creation request containing the transaction ID.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A 201 Created response containing the newly created payment, or an error response.</returns>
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

    /// <summary>
    /// Retrieves a specific payment by its identifier.
    /// </summary>
    /// <param name="dbContext">The payment database context.</param>
    /// <param name="id">The payment ID to retrieve.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A 200 OK response containing the payment, or a 404 Not Found if the payment does not exist.</returns>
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

    /// <summary>
    /// Updates the status of an existing payment.
    /// </summary>
    /// <param name="dbContext">The payment database context.</param>
    /// <param name="id">The payment ID to update.</param>
    /// <param name="request">The update request containing the new status.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A 200 OK response with the updated payment, or a 404 Not Found if the payment does not exist.</returns>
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

/// <summary>
/// Represents a request to create a new payment.
/// </summary>
/// <param name="TransactionId">The unique identifier of the transaction for which to create a payment.</param>
public sealed record CreatePaymentRequest(Guid TransactionId);

/// <summary>
/// Represents a request to update the status of a payment.
/// </summary>
/// <param name="Status">The new status for the payment.</param>
public sealed record UpdatePaymentStatusRequest(string Status);
