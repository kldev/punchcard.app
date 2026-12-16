using Dapper;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Auth;

/// <summary>
/// GET /api/my/sessions: the signed-in person's open sessions (not ended, younger than Session__MaxAge, used within
/// Session__IdleTimeout), the newest first, each with where it started (the address and browser of its sign-in) and
/// whether it is this one. Every role; 401 without a session.
/// </summary>
public static class ListMySessions
{
    public sealed record Response(
        long Id,
        DateTime StartedAt,
        DateTime LastUsedAt,
        string? IpAddress,
        string? UserAgent,
        bool Current
    );

    public sealed record Query(long AccountId, long? SessionId) : IQuery<IReadOnlyList<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Auth.MySessions, Endpoint)
            .RequireSignedIn()
            .WithName(nameof(ListMySessions))
            .WithSummary("Get my open sessions");

    private static async Task<Ok<IReadOnlyList<Response>>> Endpoint(
        ICurrentPerson person,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Query(person.UserId!.Value, person.SessionId), ct));

    /// <summary>Reads the view app.session_list; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db, IOptions<SessionLifetimeOptions> lifetime, TimeProvider clock)
        : IQueryHandler<Query, IReadOnlyList<Response>>
    {
        public async ValueTask<IReadOnlyList<Response>> Handle(Query query, CancellationToken ct)
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var startedAfter = now - lifetime.Value.MaxAge;
            var usedAfter = now - lifetime.Value.IdleTimeout;
            return await db
                .Sessions.Where(s =>
                    s.AccountId == query.AccountId
                    && s.EndedAt == null
                    && s.StartedAt > startedAfter
                    && s.LastUsedAt > usedAfter
                )
                .OrderByDescending(s => s.StartedAt)
                .ThenByDescending(s => s.Id)
                .Select(s => new Response(
                    s.Id,
                    s.StartedAt,
                    s.LastUsedAt,
                    s.IpAddress,
                    s.UserAgent,
                    s.Id == query.SessionId
                ))
                .ToListAsync(ct);
        }
    }
}
