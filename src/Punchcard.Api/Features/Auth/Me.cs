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

    private static async Task<Results<Ok<Response>, NotFound>> Handle(
        ICurrentPerson person,
        ReadDbContext db,
        CancellationToken ct
    )
    {
        var account = await db
            .Accounts.Where(a => a.Id == person.UserId)
            .Select(a => new Response(a.Id, a.Username))
            .SingleOrDefaultAsync(ct);
        return account is null ? TypedResults.NotFound() : TypedResults.Ok(account);
    }

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Auth.Me, Handle)
            .RequireSignedIn()
            .WithName(nameof(Me))
            .WithSummary("Get the signed-in account");
}
