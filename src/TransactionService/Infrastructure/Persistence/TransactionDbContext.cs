using Microsoft.EntityFrameworkCore;
using TransactionService.Domain.Entities;

namespace TransactionService.Infrastructure.Persistence;

/// <summary>
/// Entity Framework Core database context for TransactionService.
/// </summary>
/// <remarks>
/// This context manages the persistence and retrieval of Transaction entities and ProcessedMessage records to and from PostgreSQL.
/// ProcessedMessages are used for idempotency tracking in event consumption.
/// </remarks>
public sealed class TransactionDbContext : DbContext
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TransactionDbContext"/> class.
    /// </summary>
    /// <param name="options">The database context options.</param>
    public TransactionDbContext(DbContextOptions<TransactionDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Gets the database set for transactions.
    /// </summary>
    public DbSet<Transaction> Transactions => Set<Transaction>();

    /// <summary>
    /// Gets the database set for processed messages (for idempotency tracking).
    /// </summary>
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    /// <summary>
    /// Configures the entity models for the database context.
    /// </summary>
    /// <param name="modelBuilder">The model builder instance.</param>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProcessedMessage>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.MessageId).IsUnique();
            entity.Property(x => x.MessageId).HasMaxLength(128);
        });
    }
}
