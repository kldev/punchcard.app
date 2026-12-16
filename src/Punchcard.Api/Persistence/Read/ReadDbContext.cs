using Microsoft.EntityFrameworkCore;

namespace Punchcard.Api.Persistence.Read;

/// <summary>
/// Read-only EF model over views and table functions. No tables, no migrations (Liquibase owns the schema), no
/// SaveChanges (writes are procedures through DbSession). No person yet: it reads everything.
/// </summary>
public sealed class ReadDbContext(DbContextOptions<ReadDbContext> options) : DbContext(options)
{
    public IQueryable<AccountRow> Accounts => Set<AccountRow>();

    public IQueryable<SignInHistoryRow> SignInHistory => Set<SignInHistoryRow>();

    public IQueryable<SessionRow> Sessions => Set<SessionRow>();

    public IQueryable<EmployeeRow> Employees => Set<EmployeeRow>();

    public IQueryable<PersonRow> People => Set<PersonRow>();

    public IQueryable<NotificationRow> Notifications => Set<NotificationRow>();

    public IQueryable<ProjectRow> Projects => Set<ProjectRow>();

    public IQueryable<AssignmentRow> Assignments => Set<AssignmentRow>();

    public IQueryable<HoursEntryRow> HoursEntries => Set<HoursEntryRow>();

    public IQueryable<MonthRow> Months => Set<MonthRow>();

    public IQueryable<MonthCommentRow> MonthComments => Set<MonthCommentRow>();

    public IQueryable<AuditSignInRow> AuditSignIns => Set<AuditSignInRow>();

    public IQueryable<AuditChangeRow> AuditChanges => Set<AuditChangeRow>();

    /// <summary>app.seed_accounts(): the accounts the seed creates, how many there should be and how many there are.</summary>
    public IQueryable<SeedAccountRow> SeedAccounts() => FromExpression(() => SeedAccounts());

    public IQueryable<SeedAccountRoleRow> SeedAccountRoles() => FromExpression(() => SeedAccountRoles());

    /// <summary>app.report_entries(@from, @to): the hours entries of a period, for the reports.</summary>
    public IQueryable<ReportEntryRow> ReportEntries(DateOnly from, DateOnly to) =>
        FromExpression(() => ReportEntries(from, to));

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

        modelBuilder.Entity<NotificationRow>(e =>
        {
            e.HasNoKey();
            e.ToView("notification_list", "app");
        });

        modelBuilder.Entity<PersonRow>(e =>
        {
            e.HasNoKey();
            e.ToView("people_list", "app");
        });

        modelBuilder.Entity<AuditSignInRow>(e =>
        {
            e.HasNoKey();
            e.ToView("audit_sign_in_list", "app");
        });

        modelBuilder.Entity<AuditChangeRow>(e =>
        {
            e.HasNoKey();
            e.ToView("audit_change_list", "app");
        });

        modelBuilder.Entity<SessionRow>(e =>
        {
            e.HasNoKey();
            e.ToView("session_list", "app");
        });

        modelBuilder.Entity<EmployeeRow>(e =>
        {
            e.HasNoKey();
            e.ToView("employee_list", "app");
        });

        modelBuilder.Entity<ProjectRow>(e =>
        {
            e.HasNoKey();
            e.ToView("project_list", "app");
        });

        modelBuilder.Entity<AssignmentRow>(e =>
        {
            e.HasNoKey();
            e.ToView("assignment_list", "app");
        });

        modelBuilder.Entity<HoursEntryRow>(e =>
        {
            e.HasNoKey();
            e.ToView("hours_entry_list", "app");
        });

        modelBuilder.Entity<MonthRow>(e =>
        {
            e.HasNoKey();
            e.ToView("month_list", "app");
        });

        modelBuilder.Entity<MonthCommentRow>(e =>
        {
            e.HasNoKey();
            e.ToView("month_comment_list", "app");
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

        modelBuilder.Entity<ReportEntryRow>(e =>
        {
            e.HasNoKey();
            e.ToTable((string?)null);
        });
        modelBuilder
            .HasDbFunction(typeof(ReadDbContext).GetMethod(nameof(ReportEntries))!)
            .HasName("report_entries")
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
