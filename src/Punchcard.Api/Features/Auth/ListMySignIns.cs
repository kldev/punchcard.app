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

/// <summary>
/// GET /api/my/sign-ins?page=1&amp;pageSize=25: the signed-in person's own sign-in attempts, the newest first: a wrong
/// password they did not type is worth noticing. Every role; 401 without a session.
/// </summary>
public static class ListMySignIns
{
    public sealed class Request
    {
        [System.ComponentModel.DataAnnotations.Range(1, int.MaxValue)]
        public int? Page { get; init; }

        [System.ComponentModel.DataAnnotations.Range(1, Slices.MaxPageSize)]
        public int? PageSize { get; init; }
    }

    public sealed record Query(long AccountId, int? Page, int? PageSize)
        : IQuery<SliceResponse<Punchcard.Api.Features.Accounts.ListSignIns.Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Auth.MySignIns, Endpoint)
            .RequireSignedIn()
            .WithName(nameof(ListMySignIns))
            .WithSummary("Get a slice of my sign-in attempts");

    private static async Task<Ok<SliceResponse<Punchcard.Api.Features.Accounts.ListSignIns.Response>>> Endpoint(
        [AsParameters] Request request,
        ICurrentPerson person,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Query(person.UserId!.Value, request.Page, request.PageSize), ct));

    /// <summary>Reads the view app.sign_in_history; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db)
        : IQueryHandler<Query, SliceResponse<Punchcard.Api.Features.Accounts.ListSignIns.Response>>
    {
        public async ValueTask<SliceResponse<Punchcard.Api.Features.Accounts.ListSignIns.Response>> Handle(
            Query query,
            CancellationToken ct
        ) =>
            await db
                .SignInHistory.Where(s => s.AccountId == query.AccountId)
                .OrderByDescending(s => s.AttemptedAt)
                .ThenByDescending(s => s.Id)
                .Select(s => new Punchcard.Api.Features.Accounts.ListSignIns.Response(
                    s.AttemptedAt,
                    s.Result,
                    s.SessionId,
                    s.LockedUntil,
                    s.IpAddress,
                    s.UserAgent
                ))
                .ToSliceAsync(query.Page, query.PageSize, ct);
    }
}
