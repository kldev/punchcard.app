using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Reports;

/// <summary>
/// GET /api/reports/week?from=&amp;to=[&amp;employeeId=][&amp;format=csv]: who worked on what? (docs/domain.md, Reports)
/// A row per person and project with their hours of each day of the period (usually a week) and the total, approved
/// and not yet. A manager and an owner read everybody; a supervisor their people (the current ones); anyone else, or a
/// person one may not read, 403 (51301). 400 (51060) for a wrong period. The CSV file has a column per day.
/// Every row of a person carries the status of their month of the period's last day (a week: its Sunday); a month not
/// in app.months is a draft.
/// </summary>
public static class WeekHours
{
    public sealed record Day(DateOnly On, decimal Hours);

    public sealed record Row(
        long EmployeeId,
        string EmployeeName,
        string ProjectCode,
        string ProjectName,
        ReportHours Hours,
        IReadOnlyList<Day> Days,
        string MonthStatus
    );

    public sealed record Response(DateOnly From, DateOnly To, ReportHours Total, IReadOnlyList<Row> Rows);

    public sealed record Request : ReportRequest
    {
        /// <summary>Only this person.</summary>
        public long? EmployeeId { get; init; }
    }

    public sealed record Query(DateOnly? From, DateOnly? To, long? EmployeeId) : IQuery<Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Reports.Week, Endpoint)
            .WithName(nameof(WeekHours))
            .WithSummary("Report of people and projects by day");

    private static async Task<Results<Ok<Response>, FileContentHttpResult>> Endpoint(
        [AsParameters] Request request,
        ISender sender,
        CancellationToken ct
    )
    {
        var response = await sender.Send(new Query(request.From, request.To, request.EmployeeId), ct);
        return request.Answer(response, new Period(response.From, response.To), "week", Csv);
    }

    private static byte[] Csv(Response response)
    {
        var days = Enumerable
            .Range(0, response.To.DayNumber - response.From.DayNumber + 1)
            .Select(response.From.AddDays)
            .ToList();
        return Common.Csv.Write(
            [
                "employee_id",
                "employee_name",
                "project_code",
                "project_name",
                .. days.Select(d => d.ToString("yyyy-MM-dd")),
                "hours",
                "approved",
                "not_approved",
                "month_status",
            ],
            response.Rows.Select(r =>
            {
                var hours = r.Days.ToDictionary(d => d.On, d => d.Hours);
                return new object?[] { r.EmployeeId, r.EmployeeName, r.ProjectCode, r.ProjectName }
                    .Concat(days.Select(d => hours.TryGetValue(d, out var h) ? (object?)h : null)) // a day without hours is empty
                    .Concat([r.Hours.Hours, r.Hours.Approved, r.Hours.NotApproved, r.MonthStatus]);
            })
        );
    }

    /// <summary>Reads app.report_entries; no transaction.</summary>
    internal sealed class Handler(ICurrentPerson person, ReadDbContext db) : IQueryHandler<Query, Response>
    {
        public async ValueTask<Response> Handle(Query query, CancellationToken ct)
        {
            var period = Period.Of(query.From, query.To);
            var entries = db.ReportEntries(period.From, period.To);
            if (!person.Can(Capability.ReadAllHours))
            {
                var supervisorId = await db.EmployeeOfAsync(person.UserId!.Value, ct);
                var people = db.Employees.Where(e => supervisorId != null && e.SupervisorId == supervisorId);
                if (
                    query.EmployeeId is { } id
                        ? !await people.AnyAsync(e => e.Id == id, ct)
                        : !await people.AnyAsync(ct)
                )
                    throw Forbidden();
                entries = entries.Where(e => e.SupervisorId == supervisorId);
            }
            if (query.EmployeeId is { } employeeId)
                entries = entries.Where(e => e.EmployeeId == employeeId);

            var days = await entries
                .GroupBy(e => new
                {
                    e.EmployeeId,
                    e.EmployeeName,
                    e.ProjectCode,
                    e.ProjectName,
                    e.Day,
                })
                .Select(g => new
                {
                    g.Key.EmployeeId,
                    g.Key.EmployeeName,
                    g.Key.ProjectCode,
                    g.Key.ProjectName,
                    g.Key.Day,
                    Minutes = g.Sum(e => e.Minutes),
                    Approved = g.Sum(e => e.Approved ? e.Minutes : 0),
                })
                .ToListAsync(ct);

            // the month of the period's last day, per person: one status for all their rows
            var month = CompanyCalendar.MonthOf(period.To);
            var ids = days.Select(d => d.EmployeeId).Distinct().ToList();
            var statuses = await db
                .Months.Where(m => m.Month == month && ids.Contains(m.EmployeeId))
                .ToDictionaryAsync(m => m.EmployeeId, m => m.Status, ct);

            var rows = days.GroupBy(d => (d.EmployeeId, d.EmployeeName, d.ProjectCode, d.ProjectName))
                .OrderBy(g => g.Key.EmployeeName, StringComparer.CurrentCulture)
                .ThenBy(g => g.Key.EmployeeId)
                .ThenBy(g => g.Key.ProjectCode, StringComparer.Ordinal)
                .Select(g => new Row(
                    g.Key.EmployeeId,
                    g.Key.EmployeeName,
                    g.Key.ProjectCode,
                    g.Key.ProjectName,
                    ReportHours.Of(g.Sum(d => d.Minutes), g.Sum(d => d.Approved)),
                    [.. g.OrderBy(d => d.Day).Select(d => new Day(d.Day, CellHours.FromMinutes(d.Minutes)))],
                    statuses.GetValueOrDefault(g.Key.EmployeeId, MonthStatus.Draft)
                ))
                .ToList();
            return new Response(
                period.From,
                period.To,
                ReportHours.Of(days.Sum(d => d.Minutes), days.Sum(d => d.Approved)),
                rows
            );
        }

        private static RefusedException Forbidden() =>
            new([
                new Problem(51301, null, "The hours of other people are for a manager, an owner, or their supervisor."),
            ]);
    }
}
