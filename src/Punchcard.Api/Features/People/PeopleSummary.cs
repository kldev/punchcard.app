using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.People;

/// <summary>
/// GET /api/people/summary: what the People screen says of everybody, whatever slice it shows: how many people, how
/// many need attention (they work here and have no account, a temporary password or a lock now), and how many active
/// owners there are (the last one may not lose the role or the account).
/// </summary>
public static class PeopleSummary
{
    public sealed record Response(int People, int NeedAttention, int ActiveOwners);

    public sealed record Query : IQuery<Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.People.Summary, Endpoint)
            .WithName(nameof(PeopleSummary))
            .WithSummary("Count people, those who need attention and active owners");

    private static async Task<Ok<Response>> Endpoint(ISender sender, CancellationToken ct) =>
        TypedResults.Ok(await sender.Send(new Query(), ct));

    /// <summary>Reads the views app.people_list and app.account_list; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, Response>
    {
        public async ValueTask<Response> Handle(Query query, CancellationToken ct) =>
            new(
                await db.People.CountAsync(ct),
                await db.People.CountAsync(p => p.NeedsAttention, ct),
                await db.Accounts.CountAsync(
                    a => a.Status == AccountStatus.Active && a.Roles != null && a.Roles.Contains(AccountRole.Owner),
                    ct
                )
            );
    }
}
