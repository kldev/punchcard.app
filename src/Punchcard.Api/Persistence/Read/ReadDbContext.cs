using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Punchcard.Api.Persistence.Read;

/// <summary>
/// Read-only EF model over views and table functions. No tables, no migrations (Liquibase owns the schema), no
/// SaveChanges (writes are procedures through DbSession). No person yet: it reads everything.
/// </summary>
public sealed class ReadDbContext(DbContextOptions<ReadDbContext> options) : DbContext(options)
{
    public IQueryable<AccountRow> Accounts => Set<AccountRow>();

    public IQueryable<SignInHistoryRow> SignInHistory => Set<SignInHistoryRow>();

    /// <summary>app.seed_accounts(): the accounts the seed creates, how many there should be and how many there are.</summary>
    public IQueryable<SeedAccountRow> SeedAccounts() => FromExpression(() => SeedAccounts());

    public IQueryable<SeedAccountRoleRow> SeedAccountRoles() => FromExpression(() => SeedAccountRoles());

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AccountRow>(e =>
        {
            e.HasNoKey();
            e.ToView("account_list", "app");
        });

        modelBuilder.Entity<SignInHistoryRow>(e =>
        {
            e.HasNoKey();
            e.ToView("sign_in_history", "app");
        });

        modelBuilder.Entity<SeedAccountRow>(e =>
        {
            e.HasNoKey();
            e.ToTable((string?)null);
        });
        modelBuilder
            .HasDbFunction(typeof(ReadDbContext).GetMethod(nameof(SeedAccounts))!)
            .HasName("seed_accounts")
            .HasSchema("app");

        modelBuilder.Entity<SeedAccountRoleRow>(e =>
        {
            e.HasNoKey();
            e.ToTable((string?)null);
        });
        modelBuilder
            .HasDbFunction(typeof(ReadDbContext).GetMethod(nameof(SeedAccountRoles))!)
            .HasName("seed_account_roles")
            .HasSchema("app");
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // datetime2 columns hold UTC; EF would read them as DateTimeKind.Unspecified.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        throw new InvalidOperationException("ReadDbContext only reads; writes are procedures through DbSession.");

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default
    ) => throw new InvalidOperationException("ReadDbContext only reads; writes are procedures through DbSession.");
}

public sealed class UtcDateTimeConverter()
    : ValueConverter<DateTime, DateTime>(v => v.ToUniversalTime(), v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

/// <summary>A row of the view account_list.</summary>
public sealed class AccountRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("username")]
    public required string Username { get; init; }

    [Column("status")]
    public required string Status { get; init; }

    [Column("failed_attempts")]
    public short FailedAttempts { get; init; }

    [Column("locked_until")]
    public DateTime? LockedUntil { get; init; }

    [Column("last_sign_in_at")]
    public DateTime? LastSignInAt { get; init; }

    [Column("changed_at")]
    public DateTime? ChangedAt { get; init; }
}

/// <summary>A row of app.seed_accounts().</summary>
public sealed class SeedAccountRow
{
    [Column("username")]
    public required string Username { get; init; }

    [Column("kind")]
    public required string Kind { get; init; }

    [Column("expected")]
    public int Expected { get; init; }

    [Column("existing")]
    public int Existing { get; init; }
}

/// <summary>A row of app.seed_account_roles(): a role the seed gives, and whether the account has it.</summary>
public sealed class SeedAccountRoleRow
{
    [Column("username")]
    public required string Username { get; init; }

    [Column("role")]
    public required string Role { get; init; }

    [Column("account_id")]
    public long? AccountId { get; init; }

    [Column("has_role")]
    public bool HasRole { get; init; }
}
