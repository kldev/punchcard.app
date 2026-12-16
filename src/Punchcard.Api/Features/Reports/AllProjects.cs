using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Reports;

/// <summary>
/// GET /api/reports/projects?from=&amp;to=[&amp;format=csv]: where did our time go? (docs/domain.md, Reports) Every project
/// that runs in the period or has hours in it, also with zero hours (rule 13), by code: its hours of all people,
/// approved and not yet (rule 12), its planned hours and the used part of the plan in percent; and the total. A manager
/// and an owner (403, 51300): a project report is a sum of everybody's hours. 400 (51060) for a wrong period.
/// </summary>
public static class AllProjects
{
    public sealed record Row(
        string ProjectCode,
        string ProjectName,
        string Status,
        ReportHours Hours,
        decimal? PlannedHours,
        decimal? UsedPercent
    );

    public sealed record Response(DateOnly From, DateOnly To, ReportHours Total, IReadOnlyList<Row> Rows);

    public sealed record Query(DateOnly? From, DateOnly? To) : IQuery<Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Reports.Projects, Endpoint)
            .RequireRole(AccountRole.Manager, AccountRole.Owner)
            .WithName(nameof(AllProjects))
            .WithSummary("Report of the hours of all projects");

    private static async Task<Results<Ok<Response>, FileContentHttpResult>> Endpoint(
        [AsParameters] ReportRequest request,
        ISender sender,
        CancellationToken ct
    )
    {
        var response = await sender.Send(new Query(request.From, request.To), ct);
        return request.Answer(response, new Period(response.From, response.To), "projects", Csv);
    }

    private static byte[] Csv(Response response) =>
        Common.Csv.Write(
            [
                "project_code",
                "project_name",
                "status",
                "hours",
                "approved",
                "not_approved",
                "planned_hours",
                "used_percent",
            ],
            response.Rows.Select(r =>
                new object?[]
                {
                    r.ProjectCode,
                    r.ProjectName,
                    r.Status,
                    r.Hours.Hours,
                    r.Hours.Approved,
                    r.Hours.NotApproved,
                    r.PlannedHours,
                    r.UsedPercent,
                }
            )
        );

    /// <summary>The used part of the plan in percent, whole; none without a plan.</summary>
    internal static decimal? UsedPercent(int minutes, int? plannedMinutes) =>
        plannedMinutes is int planned && planned > 0 ? Math.Round(minutes * 100m / planned) : null;

    /// <summary>Reads app.report_entries and app.project_list; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, Response>
    {
        public async ValueTask<Response> Handle(Query query, CancellationToken ct)
        {
            var period = Period.Of(query.From, query.To);
            var hours = await db.ReportEntries(period.From, period.To)
                .GroupBy(e => e.ProjectCode)
                .Select(g => new
                {
                    Code = g.Key,
                    Minutes = g.Sum(e => e.Minutes),
                    Approved = g.Sum(e => e.Approved ? e.Minutes : 0),
                })
                .ToDictionaryAsync(h => h.Code, ct);
            var codes = hours.Keys.ToList();
            var projects = await db
                .Projects.Where(p =>
                    (p.StartsOn <= period.To && (p.EndsOn == null || p.EndsOn >= period.From)) || codes.Contains(p.Code)
                )
                .OrderBy(p => p.Code)
                .ToListAsync(ct);

            var rows = projects
                .Select(p =>
                {
                    var h = hours.GetValueOrDefault(p.Code);
                    var minutes = h?.Minutes ?? 0;
                    return new Row(
                        p.Code,
                        p.Name,
                        p.Status,
                        ReportHours.Of(minutes, h?.Approved ?? 0),
                        p.PlannedMinutes is { } planned ? CellHours.FromMinutes(planned) : null,
                        UsedPercent(minutes, p.PlannedMinutes)
                    );
                })
                .ToList();
            return new Response(
                period.From,
                period.To,
                ReportHours.Of(hours.Values.Sum(h => h.Minutes), hours.Values.Sum(h => h.Approved)),
                rows
            );
        }
    }
}
