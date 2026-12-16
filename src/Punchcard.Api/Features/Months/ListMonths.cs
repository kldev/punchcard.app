using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Months;

/// <summary>
/// GET /api/months?page=1&amp;pageSize=25: the sent months waiting for the signed-in person's decision (docs/domain.md, Who
/// may do what): of the people they supervise now, and for an owner also of the people without a supervisor; never their
/// own. Oldest month first, then by name. Each with its hours and the version a decision sends back. Every role: a
/// person nobody reports to gets an empty list.
/// ?status=approved&amp;status=returned&amp;month=2026-10-01: the decided months instead (Approvals, Decided), the newest
/// month first: of the same people, and for an owner who reopens (reopen_month) also every approved month but their own;
/// month is any day of one month. Each names who took the last action: who decided, or who reopened.
/// </summary>
public static class ListMonths
{
    /// <summary>The statuses the list can show: what waits for a decision, and what was decided.</summary>
    public static readonly string[] Statuses = [MonthStatus.Submitted, MonthStatus.Approved, MonthStatus.Returned];

    public sealed class Request : IValidatableObject
    {
        /// <summary>Any of submitted, approved, returned; none = submitted (the months waiting).</summary>
        public string[]? Status { get; init; }

        /// <summary>Any day of one month: only that month.</summary>
        public DateOnly? Month { get; init; }

        [Range(1, int.MaxValue)]
        public int? Page { get; init; }

        [Range(1, Slices.MaxPageSize)]
        public int? PageSize { get; init; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            foreach (var status in Status ?? [])
                if (!Statuses.Contains(status))
                    yield return new ValidationResult(
                        $"The status '{status}' is not one of: {string.Join(", ", Statuses)}.",
                        [nameof(Status)]
                    );
        }
    }

    public sealed record Response(
        long EmployeeId,
        string EmployeeName,
        DateOnly Month,
        string Status,
        byte[] RowVersion,
        DateTime StatusChangedAt,
        string? StatusChangedByName,
        decimal Hours,
        int LongDays
    );

    public sealed record Query(
        long AccountId,
        bool Owner,
        bool Reopens,
        IReadOnlyList<string> Statuses,
        DateOnly? Month,
        int? Page,
        int? PageSize
    ) : IQuery<SliceResponse<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Months.List, Endpoint)
            .WithName(nameof(ListMonths))
            .WithSummary("Get a slice of the months waiting for my decision, or of those decided");

    private static async Task<Ok<SliceResponse<Response>>> Endpoint(
        [AsParameters] Request request,
        ICurrentPerson person,
        ISender sender,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await sender.Send(
                new Query(
                    person.UserId!.Value,
                    person.Can(Capability.DecideWithoutSupervisor),
                    person.Can(Capability.ReopenMonth),
                    request.Status is { Length: > 0 } statuses ? statuses : [MonthStatus.Submitted],
                    request.Month is { } month ? CompanyCalendar.MonthOf(month) : null,
                    request.Page,
                    request.PageSize
                ),
                ct
            )
        );

    /// <summary>Reads the views; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, SliceResponse<Response>>
    {
        public async ValueTask<SliceResponse<Response>> Handle(Query query, CancellationToken ct)
        {
            var me = await db.EmployeeOfAsync(query.AccountId, ct);
            var waiting = query.Statuses is [MonthStatus.Submitted];
            var months = db.Months.Where(m => query.Statuses.Contains(m.Status));
            months = waiting
                ? months.DecidedBy(me, query.Owner)
                : months.DecidedOrReopenedBy(me, query.Owner, query.Reopens);
            if (query.Month is { } month)
                months = months.Where(m => m.Month == month);

            // The waiting months oldest first (the first to decide), the decided ones newest first.
            var ordered = waiting
                ? months.OrderBy(m => m.Month).ThenBy(m => m.EmployeeName).ThenBy(m => m.Id)
                : months.OrderByDescending(m => m.Month).ThenBy(m => m.EmployeeName).ThenBy(m => m.Id);
            return await ordered
                .Select(m => new Response(
                    m.EmployeeId,
                    m.EmployeeName,
                    m.Month,
                    m.Status,
                    m.RowVersion,
                    m.StatusChangedAt,
                    m.StatusChangedByName,
                    m.Minutes / 60m,
                    m.LongDays
                ))
                .ToSliceAsync(query.Page, query.PageSize, ct);
        }
    }
}
