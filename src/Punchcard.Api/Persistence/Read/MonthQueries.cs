using Microsoft.EntityFrameworkCore;

namespace Punchcard.Api.Persistence.Read;

/// <summary>
/// Who may read and decide about the months of others (docs/domain.md, Who may do what), the same as app.month_act: the
/// current supervisor of the person decides, an owner for people without one; a manager and an owner read all months.
/// Nobody decides about their own month.
/// </summary>
public static class MonthQueries
{
    /// <summary>The employee of the signed-in account; null for an account without one, such as the system account.</summary>
    public static Task<long?> EmployeeOfAsync(this ReadDbContext db, long accountId, CancellationToken ct) =>
        db.Employees.Where(e => e.AccountId == accountId).Select(e => (long?)e.Id).SingleOrDefaultAsync(ct);

    /// <summary>Months the person decides about now: of their people, and for an owner of those without a supervisor.</summary>
    public static IQueryable<MonthRow> DecidedBy(this IQueryable<MonthRow> months, long? employeeId, bool owner) =>
        employeeId is { } me
            ? months.Where(m => m.EmployeeId != me && (m.SupervisorId == me || (owner && m.SupervisorId == null)))
            : months.Where(m => owner && m.SupervisorId == null);
}
