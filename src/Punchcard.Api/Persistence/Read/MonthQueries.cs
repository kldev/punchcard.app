using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;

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

    /// <summary>
    /// The decided months the person sees in Approvals: those they decide about now (DecidedBy), and for an owner who
    /// reopens (reopen_month) also every approved month but their own, as app.month_act lets them reopen it.
    /// </summary>
    public static IQueryable<MonthRow> DecidedOrReopenedBy(
        this IQueryable<MonthRow> months,
        long? employeeId,
        bool owner,
        bool reopens
    ) =>
        months.Where(m =>
            (employeeId == null || m.EmployeeId != employeeId)
            && (
                (employeeId != null && m.SupervisorId == employeeId)
                || (owner && m.SupervisorId == null)
                || (reopens && m.Status == MonthStatus.Approved)
            )
        );

    /// <summary>Months the person may read: their own, of their people, and every month for a manager and an owner.</summary>
    public static IQueryable<MonthRow> VisibleTo(this IQueryable<MonthRow> months, long? employeeId, bool readsAll) =>
        readsAll ? months
        : employeeId is { } me ? months.Where(m => m.EmployeeId == me || m.SupervisorId == me)
        : months.Where(m => false);

    /// <summary>51403: the month does not exist, or the person may not see it.</summary>
    public static RefusedException NotFound() =>
        new([new Problem(51403, null, "The month does not exist, or you may not see it.")]);
}
