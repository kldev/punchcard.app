using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Reports;

/// <summary>
/// GET /api/reports/my-hours?from=2026-10-01&amp;to=2026-10-31[&amp;format=csv]: what did I do? (docs/domain.md, Reports) The
/// signed-in person's own hours of the period by project and week, each with how many are approved and how many not yet,
/// and the total. Every role; only one's own hours. 400 (51060) for a wrong period.
/// </summary>
public static class MyHours
{
    public sealed record Row(string ProjectCode, string ProjectName, DateOnly Week, ReportHours Hours);

    public sealed record Response(DateOnly From, DateOnly To, ReportHours Total, IReadOnlyList<Row> Rows);

    public sealed record Query(long AccountId, DateOnly? From, DateOnly? To) : IQuery<Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Reports.MyHours, Endpoint)
            .WithName(nameof(MyHours))
            .WithSummary("Report of my hours by project and week");

    private static async Task<Results<Ok<Response>, FileContentHttpResult>> Endpoint(
        [AsParameters] ReportRequest request,
        ICurrentPerson person,
        ISender sender,
        CancellationToken ct
    )
    {
        var response = await sender.Send(new Query(person.UserId!.Value, request.From, request.To), ct);
        return request.Answer(response, new Period(response.From, response.To), "my-hours", Csv);
    }

    private static byte[] Csv(Response response) =>
        Common.Csv.Write(
            ["project_code", "project_name", "week", "hours", "approved", "not_approved"],
            response.Rows.Select(r =>
                new object?[]
                {
                    r.ProjectCode,
                    r.ProjectName,
                    r.Week,
                    r.Hours.Hours,
                    r.Hours.Approved,
                    r.Hours.NotApproved,
                }
            )
        );

    /// <summary>Reads app.report_entries; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, Response>
    {
        public async ValueTask<Response> Handle(Query query, CancellationToken ct)
        {
            var period = Period.Of(query.From, query.To);
            var rows = await db.ReportEntries(period.From, period.To)
                .Where(e => e.AccountId == query.AccountId)
                .GroupBy(e => new
                {
                    e.ProjectCode,
                    e.ProjectName,
                    e.Week,
                })
                .Select(g => new
                {
                    g.Key.ProjectCode,
                    g.Key.ProjectName,
                    g.Key.Week,
                    Minutes = g.Sum(e => e.Minutes),
                    Approved = g.Sum(e => e.Approved ? e.Minutes : 0),
                })
                .OrderBy(r => r.ProjectCode)
                .ThenBy(r => r.Week)
                .ToListAsync(ct);

            return new Response(
                period.From,
                period.To,
                ReportHours.Of(rows.Sum(r => r.Minutes), rows.Sum(r => r.Approved)),
                [
                    .. rows.Select(r => new Row(
                        r.ProjectCode,
                        r.ProjectName,
                        r.Week,
                        ReportHours.Of(r.Minutes, r.Approved)
                    )),
                ]
            );
        }
    }
}
