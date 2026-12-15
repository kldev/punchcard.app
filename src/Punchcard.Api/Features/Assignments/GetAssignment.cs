using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Assignments;

/// <summary>
/// GET /api/assignments/{id}: one assignment. A manager and an owner (403, 51300 for anyone else); an assignment that
/// does not exist is 404 (51402).
/// </summary>
public static class GetAssignment
{
    public sealed record Query(long Id) : IQuery<ListAssignments.Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Assignments.One, Endpoint)
            .RequireRole(AccountRole.Manager, AccountRole.Owner)
            .WithName(nameof(GetAssignment))
            .WithSummary("Get an assignment");

    private static async Task<Ok<ListAssignments.Response>> Endpoint(long id, ISender sender, CancellationToken ct) =>
        TypedResults.Ok(await sender.Send(new Query(id), ct));

    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, ListAssignments.Response>
    {
        public async ValueTask<ListAssignments.Response> Handle(Query query, CancellationToken ct) =>
            await db.Assignments.Where(a => a.Id == query.Id).AsResponses().SingleOrDefaultAsync(ct)
            ?? throw new RefusedException([new Problem(51402, null, "The assignment does not exist.")]);
    }
}
