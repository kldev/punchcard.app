using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Accounts;

/// <summary>
/// GET /api/accounts/{id}/sign-ins?result=wrong_password&amp;page=1&amp;pageSize=25: a slice of an account's sign-in
/// attempts, the newest first. Only an owner (docs/domain.md: an owner manages accounts); a missing account is 404 (51405).
/// </summary>
public static class ListSignIns
{
    /// <summary>The query string, checked by the built-in validation before the endpoint runs.</summary>
    public sealed class Request : IValidatableObject
    {
        /// <summary>Any of the results; none = all.</summary>
        public string[]? Result { get; init; }

        [Range(1, int.MaxValue)]
        public int? Page { get; init; }

        [Range(1, Slices.MaxPageSize)]
        public int? PageSize { get; init; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            foreach (var result in Result ?? [])
                if (!SignInResult.OfAccount.Contains(result))
                    yield return new ValidationResult(
                        $"The result '{result}' is not one of: {string.Join(", ", SignInResult.OfAccount)}.",
                        [nameof(Result)]
                    );
        }
    }

    public sealed record Response(
        DateTime AttemptedAt,
        string Result,
        long? SessionId,
        DateTime? LockedUntil,
        string? IpAddress,
        string? UserAgent
    );

    public sealed record Query(long AccountId, IReadOnlyList<string> Results, int? Page, int? PageSize)
        : IQuery<SliceResponse<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Accounts.SignIns, Endpoint)
            .RequireCapability(Capability.ManageAccounts)
            .WithName(nameof(ListSignIns))
            .WithSummary("Get a slice of an account's sign-in attempts");

    private static async Task<Ok<SliceResponse<Response>>> Endpoint(
        long id,
        [AsParameters] Request request,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Query(id, request.Result ?? [], request.Page, request.PageSize), ct));

    /// <summary>Reads the view app.sign_in_history; no transaction (TransactionBehavior lets queries through).</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, SliceResponse<Response>>
    {
        public async ValueTask<SliceResponse<Response>> Handle(Query query, CancellationToken ct)
        {
            if (!await db.Accounts.WithId(query.AccountId).AnyAsync(ct))
                throw new RefusedException([new Problem(51405, null, "The account does not exist.")]);

            var attempts = db.SignInHistory.Where(s => s.AccountId == query.AccountId);
            if (query.Results.Count > 0)
                attempts = attempts.Where(s => query.Results.Contains(s.Result));

            // id breaks ties of the same millisecond: a stable order, so no row moves between slices.
            return await attempts
                .OrderByDescending(s => s.AttemptedAt)
                .ThenByDescending(s => s.Id)
                .Select(s => new Response(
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
}
