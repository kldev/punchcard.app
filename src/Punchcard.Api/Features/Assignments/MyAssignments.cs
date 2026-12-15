using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Assignments;

/// <summary>
/// GET /api/my/assignments?on=2026-12-15: the signed-in person's own assignments, the rows of their hours sheet; every
/// role. <c>on</c> keeps those that cover the day. A person without an employee row (the system account) has none.
/// </summary>
public static class MyAssignments
{
    public sealed record Query(long AccountId, DateOnly? On) : IQuery<IReadOnlyList<ListAssignments.Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Assignments.Mine, Endpoint)
            .WithName(nameof(MyAssignments))
            .WithSummary("Get my assignments");

    private static async Task<Ok<IReadOnlyList<ListAssignments.Response>>> Endpoint(
        DateOnly? on,
        ICurrentPerson person,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Query(person.UserId!.Value, on), ct));

    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, IReadOnlyList<ListAssignments.Response>>
    {
        public async ValueTask<IReadOnlyList<ListAssignments.Response>> Handle(Query query, CancellationToken ct) =>
            await db
                .Assignments.Where(a => a.AccountId == query.AccountId)
                .On(query.On)
                .InOrder()
                .AsResponses()
                .ToListAsync(ct);
    }
}
