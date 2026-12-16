using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Hours;

/// <summary>
/// GET /api/my/weeks/{day}: the signed-in person's week with the day in it, as the hours sheet shows it (docs/domain.md,
/// Screens): a row for every project the person is assigned to in the week or has hours on, the cells with their row
/// versions, the totals of the days and the week, and the months of the week with their status and the version sending
/// takes (two when the week spans two months; a month without hours is draft, without a version). Every role; only one's
/// own hours.
/// </summary>
public static class GetWeek
{
    public sealed record Cell(DateOnly Day, decimal Hours, string? Note, byte[] RowVersion);

    public sealed record Assigned(DateOnly From, DateOnly? To);

    public sealed record Row(
        string ProjectCode,
        string ProjectName,
        string ProjectStatus,
        IReadOnlyList<Assigned> Assigned,
        IReadOnlyList<Cell> Cells,
        decimal Total
    );

    public sealed record Day(DateOnly Date, decimal Hours);

    /// <summary>A month of the week: its status and the version sending it takes (none for a month without hours).</summary>
    public sealed record Month(DateOnly First, string Status, byte[]? RowVersion);

    public sealed record Response(
        DateOnly Week,
        IReadOnlyList<Row> Rows,
        IReadOnlyList<Day> Days,
        decimal Total,
        IReadOnlyList<Month> Months
    );

    public sealed record Query(long AccountId, DateOnly Day) : IQuery<Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group.MapGet(ApiEndpoints.Hours.Week, Endpoint).WithName(nameof(GetWeek)).WithSummary("Get my hours of a week");

    private static async Task<Ok<Response>> Endpoint(
        DateOnly day,
        ICurrentPerson person,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Query(person.UserId!.Value, day), ct));

    /// <summary>The totals of the days of a week, Monday to Sunday, from its cells.</summary>
    internal static IReadOnlyList<Day> Days(DateOnly week, IEnumerable<(DateOnly Day, int Minutes)> cells)
    {
        var byDay = cells.GroupBy(c => c.Day).ToDictionary(g => g.Key, g => g.Sum(c => c.Minutes));
        return
        [
            .. Enumerable
                .Range(0, 7)
                .Select(i => week.AddDays(i))
                .Select(d => new Day(d, CellHours.FromMinutes(byDay.GetValueOrDefault(d)))),
        ];
    }

    /// <summary>Reads the views; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, Response>
    {
        public async ValueTask<Response> Handle(Query query, CancellationToken ct)
        {
            var week = CompanyCalendar.WeekOf(query.Day);
            var sunday = week.AddDays(6);

            var entries = await db
                .HoursEntries.Where(h => h.AccountId == query.AccountId && h.Day >= week && h.Day <= sunday)
                .ToListAsync(ct);
            var assignments = await db
                .Assignments.Where(a =>
                    a.AccountId == query.AccountId && a.From <= sunday && (a.To == null || a.To >= week)
                )
                .ToListAsync(ct);
            var codes = entries.Select(e => e.ProjectCode).Union(assignments.Select(a => a.ProjectCode)).ToList();
            var projects = await db.Projects.Where(p => codes.Contains(p.Code)).ToDictionaryAsync(p => p.Code, ct);
            var months = new[] { CompanyCalendar.MonthOf(week), CompanyCalendar.MonthOf(sunday) }.Distinct().ToList();
            var statuses = await db
                .Months.Where(m => m.AccountId == query.AccountId && months.Contains(m.Month))
                .ToDictionaryAsync(m => m.Month, ct);

            var rows = codes
                .Order(StringComparer.Ordinal)
                .Select(code =>
                {
                    var cells = entries
                        .Where(e => e.ProjectCode == code)
                        .OrderBy(e => e.Day)
                        .Select(e => new Cell(e.Day, CellHours.FromMinutes(e.Minutes), e.Note, e.RowVersion))
                        .ToList();
                    return new Row(
                        code,
                        projects[code].Name,
                        projects[code].Status,
                        [
                            .. assignments
                                .Where(a => a.ProjectCode == code)
                                .OrderBy(a => a.From)
                                .Select(a => new Assigned(a.From, a.To)),
                        ],
                        cells,
                        cells.Sum(c => c.Hours)
                    );
                })
                .ToList();

            return new Response(
                week,
                rows,
                Days(week, entries.Select(e => (e.Day, e.Minutes))),
                CellHours.FromMinutes(entries.Sum(e => e.Minutes)),
                [
                    .. months.Select(m =>
                        statuses.TryGetValue(m, out var row)
                            ? new Month(m, row.Status, row.RowVersion)
                            : new Month(m, MonthStatus.Draft, null)
                    ),
                ]
            );
        }
    }
}
