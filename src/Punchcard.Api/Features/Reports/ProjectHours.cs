using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Reports;

/// <summary>
/// GET /api/reports/projects/{code}?from=&amp;to=[&amp;format=csv]: how much work did a project take? (docs/domain.md,
/// Reports) Its hours of the period, of all people: in total, by person, by week, and by person and week; each approved
/// and not yet (rule 12); with its planned hours and the used part of the plan. A manager and an owner (403, 51300);
/// 404 (51401) for a project that does not exist; 400 (51060) for a wrong period. The CSV file has the person and week
/// rows.
/// </summary>
public static class ProjectHours
{
    public sealed record Person(long EmployeeId, string EmployeeName, ReportHours Hours);

    public sealed record Week(DateOnly Monday, ReportHours Hours);

    public sealed record Row(long EmployeeId, string EmployeeName, DateOnly Week, ReportHours Hours);

    public sealed record Response(
        string ProjectCode,
        string ProjectName,
        string Status,
        DateOnly From,
        DateOnly To,
        ReportHours Total,
        decimal? PlannedHours,
        decimal? UsedPercent,
        IReadOnlyList<Person> People,
        IReadOnlyList<Week> Weeks,
        IReadOnlyList<Row> Rows
    );

    public sealed record Query(string Code, DateOnly? From, DateOnly? To) : IQuery<Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Reports.Project, Endpoint)
            .RequireRole(AccountRole.Manager, AccountRole.Owner)
            .WithName(nameof(ProjectHours))
            .WithSummary("Report of the hours of a project");

    private static async Task<Results<Ok<Response>, FileContentHttpResult>> Endpoint(
        string code,
        [AsParameters] ReportRequest request,
        ISender sender,
        CancellationToken ct
    )
    {
        var response = await sender.Send(new Query(code, request.From, request.To), ct);
        return request.Answer(response, new Period(response.From, response.To), $"project-{response.ProjectCode}", Csv);
    }

    private static byte[] Csv(Response response) =>
        Common.Csv.Write(
            ["employee_id", "employee_name", "week", "hours", "approved", "not_approved"],
            response.Rows.Select(r =>
                new object?[]
                {
                    r.EmployeeId,
                    r.EmployeeName,
                    r.Week,
                    r.Hours.Hours,
                    r.Hours.Approved,
                    r.Hours.NotApproved,
                }
            )
        );

    /// <summary>Reads app.project_list and app.report_entries; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, Response>
    {
        public async ValueTask<Response> Handle(Query query, CancellationToken ct)
        {
            var code = ProjectCode.OfRoute(query.Code);
            var period = Period.Of(query.From, query.To);
            var project = await db.Projects.Where(p => p.Code == code).SingleOrDefaultAsync(ct)
                ?? throw new RefusedException([new Problem(51401, null, "The project does not exist.")]);
            var cells = await db.ReportEntries(period.From, period.To)
                .Where(e => e.ProjectCode == code)
                .GroupBy(e => new
                {
                    e.EmployeeId,
                    e.EmployeeName,
                    e.Week,
                })
                .Select(g => new
                {
                    g.Key.EmployeeId,
                    g.Key.EmployeeName,
                    g.Key.Week,
                    Minutes = g.Sum(e => e.Minutes),
                    Approved = g.Sum(e => e.Approved ? e.Minutes : 0),
                })
                .ToListAsync(ct);

            var minutes = cells.Sum(c => c.Minutes);
            return new Response(
                project.Code,
                project.Name,
                project.Status,
                period.From,
                period.To,
                ReportHours.Of(minutes, cells.Sum(c => c.Approved)),
                project.PlannedMinutes is { } planned ? CellHours.FromMinutes(planned) : null,
                AllProjects.UsedPercent(minutes, project.PlannedMinutes),
                [
                    .. cells
                        .GroupBy(c => (c.EmployeeId, c.EmployeeName))
                        .OrderBy(g => g.Key.EmployeeName, StringComparer.CurrentCulture)
                        .ThenBy(g => g.Key.EmployeeId)
                        .Select(g => new Person(
                            g.Key.EmployeeId,
                            g.Key.EmployeeName,
                            ReportHours.Of(g.Sum(c => c.Minutes), g.Sum(c => c.Approved))
                        )),
                ],
                [
                    .. cells
                        .GroupBy(c => c.Week)
                        .OrderBy(g => g.Key)
                        .Select(g => new Week(g.Key, ReportHours.Of(g.Sum(c => c.Minutes), g.Sum(c => c.Approved)))),
                ],
                [
                    .. cells
                        .OrderBy(c => c.EmployeeName, StringComparer.CurrentCulture)
                        .ThenBy(c => c.EmployeeId)
                        .ThenBy(c => c.Week)
                        .Select(c => new Row(
                            c.EmployeeId,
                            c.EmployeeName,
                            c.Week,
                            ReportHours.Of(c.Minutes, c.Approved)
                        )),
                ]
            );
        }
    }
}
