using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Accounts;

/// <summary>GET /api/accounts: every account, by username. No person yet, so no narrowing.</summary>
public static class ListAccounts
{
    public sealed record Response(
        long Id,
        string Username,
        string Status,
        int FailedAttempts,
        DateTime? LockedUntil,
        DateTime? LastSignInAt
    );

    public static async Task<Ok<List<Response>>> Handle(ReadDbContext db, CancellationToken ct) =>
        TypedResults.Ok(
            await db.Accounts
                .OrderBy(a => a.Username)
                .Select(a => new Response(a.Id, a.Username, a.Status, a.FailedAttempts, a.LockedUntil, a.LastSignInAt))
                .ToListAsync(ct)
        );

    public static IEndpointRouteBuilder MapListAccounts(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiEndpoints.Accounts, Handle).WithName(nameof(ListAccounts)).WithTags("Accounts");
        return app;
    }
}
