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
/// </summary>
public static class ListMonths
{
    public sealed class Request
    {
        [Range(1, int.MaxValue)]
        public int? Page { get; init; }

        [Range(1, Slices.MaxPageSize)]
        public int? PageSize { get; init; }
    }

    public sealed record Response(
        long EmployeeId,
        string EmployeeName,
        DateOnly Month,
        string Status,
        byte[] RowVersion,
        DateTime StatusChangedAt,
        decimal Hours,
        int LongDays
    );

    public sealed record Query(long AccountId, bool Owner, int? Page, int? PageSize) : IQuery<SliceResponse<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Months.List, Endpoint)
            .WithName(nameof(ListMonths))
            .WithSummary("Get a slice of the months waiting for my decision");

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
            return await db
                .Months.Where(m => m.Status == MonthStatus.Submitted)
                .DecidedBy(me, query.Owner)
                .OrderBy(m => m.Month)
                .ThenBy(m => m.EmployeeName)
                .ThenBy(m => m.Id)
                .Select(m => new Response(
                    m.EmployeeId,
                    m.EmployeeName,
                    m.Month,
                    m.Status,
                    m.RowVersion,
                    m.StatusChangedAt,
                    m.Minutes / 60m,
                    m.LongDays
                ))
                .ToSliceAsync(query.Page, query.PageSize, ct);
        }
    }
}
