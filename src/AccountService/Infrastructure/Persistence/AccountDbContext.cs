using AccountService.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AccountService.Infrastructure.Persistence;

/// <summary>
/// Entity Framework Core database context for AccountService.
/// </summary>
/// <remarks>
/// This context manages the persistence and retrieval of Account entities to and from PostgreSQL.
/// It is configured with Npgsql as the database provider.
/// </remarks>
public sealed class AccountDbContext : DbContext
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AccountDbContext"/> class.
    /// </summary>
    /// <param name="options">The database context options.</param>
    public AccountDbContext(DbContextOptions<AccountDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Gets the database set for accounts.
    /// </summary>
    public DbSet<Account> Accounts => Set<Account>();
}
