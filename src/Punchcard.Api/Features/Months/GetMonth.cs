using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Months;

/// <summary>
/// GET /api/months/{employeeId}/{month}: a person's month as the one who decides about it reads it (docs/recording-hours.md,
/// Deciding): its status, the version a decision sends back, the hours by project and by day, and the comments in the
/// order they were added. After a return, every entry saved since then is marked, so the supervisor checks only those;
/// days above 12 hours of all projects are listed in LongDays (docs/domain.md, rule 4).
/// Visible to the person, their current supervisor, a manager and an owner; to anybody else, a former supervisor too, the
/// month does not exist (404, 51403), as a month without hours.
/// </summary>
public static class GetMonth
{
    /// <summary>The hours of a project on a day; <c>ChangedSinceReturn</c>: saved after the last return.</summary>
    public sealed record Entry(
        string ProjectCode,
        string ProjectName,
        DateOnly Day,
        decimal Hours,
        string? Note,
        DateTime ChangedAt,
        bool ChangedSinceReturn
    );

    public sealed record Project(string ProjectCode, string ProjectName, decimal Hours);

    /// <summary>A day above 12 hours of all projects (<see cref="CellHours.LongDayMinutes"/>), marked for the supervisor.</summary>
    public sealed record LongDay(DateOnly Day, decimal Hours);

    public sealed record Response(
        long EmployeeId,
        string EmployeeName,
        DateOnly Month,
        string Status,
        byte[] RowVersion,
        DateTime StatusChangedAt,
        DateTime? ReturnedAt,
        decimal Hours,
        IReadOnlyList<Project> Projects,
        IReadOnlyList<Entry> Entries,
        IReadOnlyList<LongDay> LongDays,
        IReadOnlyList<GetMyMonth.Comment> Comments
    );

    public sealed record Query(long AccountId, bool ReadsAll, long EmployeeId, DateOnly Month) : IQuery<Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Months.One, Endpoint)
            .WithName(nameof(GetMonth))
            .WithSummary("Get a month of a person");

    private static async Task<Ok<Response>> Endpoint(
        long employeeId,
        DateOnly month,
        ICurrentPerson person,
        ISender sender,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await sender.Send(
                new Query(person.UserId!.Value, person.Can(Capability.ReadAllHours), employeeId, month),
                ct
            )
        );

    /// <summary>Reads the views; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, Response>
    {
        public async ValueTask<Response> Handle(Query query, CancellationToken ct)
        {
            var first = CompanyCalendar.MonthOf(query.Month);
            var next = first.AddMonths(1);
            var me = await db.EmployeeOfAsync(query.AccountId, ct);
            var month = await db
                .Months.VisibleTo(me, query.ReadsAll)
                .Where(m => m.EmployeeId == query.EmployeeId && m.Month == first)
                .SingleOrDefaultAsync(ct)
                ?? throw MonthQueries.NotFound();

            var entries = await (
                from h in db.HoursEntries
                join p in db.Projects on h.ProjectCode equals p.Code
                where h.EmployeeId == query.EmployeeId && h.Day >= first && h.Day < next
                orderby h.ProjectCode, h.Day
                select new Entry(
                    h.ProjectCode,
                    p.Name,
                    h.Day,
                    h.Minutes / 60m,
                    h.Note,
                    h.ChangedAt,
                    month.ReturnedAt != null && h.ChangedAt > month.ReturnedAt
                )
            ).ToListAsync(ct);

            return new Response(
                month.EmployeeId,
                month.EmployeeName,
                first,
                month.Status,
                month.RowVersion,
                month.StatusChangedAt,
                month.ReturnedAt,
                CellHours.FromMinutes(month.Minutes),
                [
                    .. entries
                        .GroupBy(e => (e.ProjectCode, e.ProjectName))
                        .Select(g => new Project(g.Key.ProjectCode, g.Key.ProjectName, g.Sum(e => e.Hours))),
                ],
                entries,
                [
                    .. entries
                        .GroupBy(e => e.Day)
                        .Where(g => g.Sum(e => e.Hours) * 60 > CellHours.LongDayMinutes)
                        .OrderBy(g => g.Key)
                        .Select(g => new LongDay(g.Key, g.Sum(e => e.Hours))),
                ],
                await GetMyMonth.CommentsAsync(db, month.Id, ct)
            );
        }
    }
}
