using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Reports;

/// <summary>
/// GET /api/reports/projects-without-people?from=&amp;to=[&amp;format=csv]: what is nobody doing? (docs/domain.md,
/// Reports) Active and planned projects running in the period that nobody is assigned to on any day of it: active ones
/// first, then planned, the longest without people first; since when nobody is on them (the day after the last
/// assignment ended, or the project's start), and the last person. A manager and an owner (403, 51300); 400 (51060)
/// for a wrong period.
/// </summary>
public static class ProjectsWithoutPeople
{
    public sealed record Row(
        string ProjectCode,
        string ProjectName,
        string Status,
        DateOnly WithoutPeopleSince,
        long? LastEmployeeId,
        string? LastEmployeeName
    );

    public sealed record Response(DateOnly From, DateOnly To, IReadOnlyList<Row> Rows);

    public sealed record Query(DateOnly? From, DateOnly? To) : IQuery<Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Reports.ProjectsWithoutPeople, Endpoint)
            .RequireRole(AccountRole.Manager, AccountRole.Owner)
            .WithName(nameof(ProjectsWithoutPeople))
            .WithSummary("Report of the projects nobody is on");

    private static async Task<Results<Ok<Response>, FileContentHttpResult>> Endpoint(
        [AsParameters] ReportRequest request,
        ISender sender,
        CancellationToken ct
    )
    {
        var response = await sender.Send(new Query(request.From, request.To), ct);
        return request.Answer(response, new Period(response.From, response.To), "projects-without-people", Csv);
    }

    private static byte[] Csv(Response response) =>
        Common.Csv.Write(
            [
                "project_code",
                "project_name",
                "status",
                "without_people_since",
                "last_employee_id",
                "last_employee_name",
            ],
            response.Rows.Select(r =>
                new object?[]
                {
                    r.ProjectCode,
                    r.ProjectName,
                    r.Status,
                    r.WithoutPeopleSince,
                    r.LastEmployeeId,
                    r.LastEmployeeName,
                }
            )
        );

    /// <summary>Reads app.project_list and app.assignment_list; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, Response>
    {
        public async ValueTask<Response> Handle(Query query, CancellationToken ct)
        {
            var period = Period.Of(query.From, query.To);
            var projects = await db
                .Projects.Where(p =>
                    (p.Status == ProjectStatus.Active || p.Status == ProjectStatus.Planned)
                    && p.StartsOn <= period.To
                    && (p.EndsOn == null || p.EndsOn >= period.From)
                    && !db.Assignments.Any(a =>
                        a.ProjectCode == p.Code && a.From <= period.To && (a.To == null || a.To >= period.From)
                    )
                )
                .Select(p => new
                {
                    p.Code,
                    p.Name,
                    p.Status,
                    p.StartsOn,
                    // The assignment that ended last before the period.
                    Last = db
                        .Assignments.Where(a => a.ProjectCode == p.Code && a.To < period.From)
                        .OrderByDescending(a => a.To)
                        .ThenByDescending(a => a.Id)
                        .Select(a => new
                        {
                            a.EmployeeId,
                            a.EmployeeName,
                            a.To,
                        })
                        .FirstOrDefault(),
                })
                .ToListAsync(ct);

            return new Response(
                period.From,
                period.To,
                [
                    .. projects
                        .Select(p => new Row(
                            p.Code,
                            p.Name,
                            p.Status,
                            p.Last?.To?.AddDays(1) ?? p.StartsOn,
                            p.Last?.EmployeeId,
                            p.Last?.EmployeeName
                        ))
                        .OrderBy(r => r.Status == ProjectStatus.Active ? 0 : 1)
                        .ThenBy(r => r.WithoutPeopleSince)
                        .ThenBy(r => r.ProjectCode, StringComparer.Ordinal),
                ]
            );
        }
    }
}
