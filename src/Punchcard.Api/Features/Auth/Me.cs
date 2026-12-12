using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Auth;

/// <summary>GET /api/auth/me: the signed-in account; 401 without a session.</summary>
public static class Me
{
    public sealed record Response(long Id, string Username);

    /// <summary>The account of the session (ICurrentPerson); null when it no longer exists.</summary>
    public sealed record Query : IQuery<Response?>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Auth.Me, Endpoint)
            .RequireSignedIn()
            .WithName(nameof(Me))
            .WithSummary("Get the signed-in account");

    private static async Task<Results<Ok<Response>, NotFound>> Endpoint(ISender sender, CancellationToken ct) =>
        await sender.Send(new Query(), ct) is { } account ? TypedResults.Ok(account) : TypedResults.NotFound();

    internal sealed class Handler(ICurrentPerson person, ReadDbContext db) : IQueryHandler<Query, Response?>
    {
        public async ValueTask<Response?> Handle(Query query, CancellationToken ct) =>
            await db
                .Accounts.Where(a => a.Id == person.UserId)
                .Select(a => new Response(a.Id, a.Username))
                .SingleOrDefaultAsync(ct);
    }
}
