using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Auth;

/// <summary>
/// GET /api/auth/me: the signed-in account, its roles, whether it must change a temporary password first (then this
/// still answers), and the owner acting as it in this session (POST /api/auth/act-as; null otherwise); 401 without a
/// session.
/// </summary>
public static class Me
{
    /// <summary>The owner who acts as the account.</summary>
    public sealed record ActedBy(long Id, string Username);

    public sealed record Response(
        long Id,
        string Username,
        IReadOnlyList<string> Roles,
        bool MustChangePassword,
        ActedBy? ActedBy = null
    );

    /// <summary>The account of the session (ICurrentPerson); null when it no longer exists.</summary>
    public sealed record Query : IQuery<Response?>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Auth.Me, Endpoint)
            .RequireSignedIn()
            .AllowedBeforePasswordChange()
            .WithName(nameof(Me))
            .WithSummary("Get the signed-in account");

    private static async Task<Results<Ok<Response>, NotFound>> Endpoint(ISender sender, CancellationToken ct) =>
        await sender.Send(new Query(), ct) is { } account ? TypedResults.Ok(account) : TypedResults.NotFound();

    internal sealed class Handler(ICurrentPerson person, ReadDbContext db) : IQueryHandler<Query, Response?>
    {
        public async ValueTask<Response?> Handle(Query query, CancellationToken ct)
        {
            var account = await db
                .Accounts.WithId(person.UserId)
                .Select(a => new { a.Id, a.Username })
                .SingleOrDefaultAsync(ct);
            var actedBy = person.ActedBy is null
                ? null
                : await db
                    .Accounts.WithId(person.ActedBy)
                    .Select(a => new ActedBy(a.Id, a.Username))
                    .SingleOrDefaultAsync(ct);
            // The roles come with the session, as they are on this request.
            return account is null
                ? null
                : new Response(account.Id, account.Username, person.Roles, person.MustChangePassword, actedBy);
        }
    }
}
