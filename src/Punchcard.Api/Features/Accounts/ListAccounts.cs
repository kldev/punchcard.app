using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Accounts;

/// <summary>
/// GET /api/accounts?search=&amp;status=active&amp;status=disabled&amp;sort=username&amp;dir=asc&amp;page=1&amp;pageSize=25:
/// a slice of the accounts. Needs a session; every signed-in person sees every account (no roles yet).
/// </summary>
public static class ListAccounts
{
    public static class Sorts
    {
        public const string Username = "username";
        public const string LastSignInAt = "lastSignInAt";
    }

    /// <summary>The query string, checked by the built-in validation before the endpoint runs.</summary>
    public sealed class Request : IValidatableObject
    {
        /// <summary>Part of the username, any case.</summary>
        [MaxLength(AccountColumns.Username)]
        public string? Search { get; init; }

        /// <summary>Any of the statuses; none = all.</summary>
        public string[]? Status { get; init; }

        [AllowedValues(null, Sorts.Username, Sorts.LastSignInAt)]
        public string? Sort { get; init; }

        [AllowedValues(null, "asc", "desc")]
        public string? Dir { get; init; }

        [Range(1, int.MaxValue)]
        public int? Page { get; init; }

        [Range(1, Slices.MaxPageSize)]
        public int? PageSize { get; init; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            foreach (var status in Status ?? [])
                if (!AccountStatus.All.Contains(status))
                    yield return new ValidationResult(
                        $"The status '{status}' is not one of: {string.Join(", ", AccountStatus.All)}.",
                        [nameof(Status)]
                    );
        }
    }

    public sealed record Response(
        long Id,
        string Username,
        string Status,
        int FailedAttempts,
        DateTime? LockedUntil,
        DateTime? LastSignInAt
    );

    public sealed record Query(
        string? Search,
        IReadOnlyList<string> Statuses,
        string? Sort,
        bool Descending,
        int? Page,
        int? PageSize
    ) : IQuery<SliceResponse<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Accounts.List, Endpoint)
            .WithName(nameof(ListAccounts))
            .WithSummary("Get a slice of accounts");

    private static async Task<Ok<SliceResponse<Response>>> Endpoint(
        [AsParameters] Request request,
        ISender sender,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await sender.Send(
                new Query(
                    request.Search,
                    request.Status ?? [],
                    request.Sort,
                    request.Dir == "desc",
                    request.Page,
                    request.PageSize
                ),
                ct
            )
        );

    /// <summary>Reads the view app.account_list; no transaction (TransactionBehavior lets queries through).</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, SliceResponse<Response>>
    {
        public async ValueTask<SliceResponse<Response>> Handle(Query query, CancellationToken ct)
        {
            var accounts = db.Accounts;

            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var search = query.Search.Trim();
                accounts = accounts.Where(a => a.Username.Contains(search));
            }

            if (query.Statuses.Count > 0)
            {
                var statuses = query.Statuses.ToArray();
                accounts = accounts.Where(a => statuses.Contains(a.Status));
            }

            // id last: a stable order, so no row moves between slices.
            accounts = query.Sort switch
            {
                Sorts.LastSignInAt when query.Descending => accounts
                    .OrderByDescending(a => a.LastSignInAt)
                    .ThenBy(a => a.Id),
                Sorts.LastSignInAt => accounts.OrderBy(a => a.LastSignInAt).ThenBy(a => a.Id),
                _ when query.Descending => accounts.OrderByDescending(a => a.Username).ThenBy(a => a.Id),
                _ => accounts.OrderBy(a => a.Username).ThenBy(a => a.Id),
            };

            return await accounts
                .Select(a => new Response(a.Id, a.Username, a.Status, a.FailedAttempts, a.LockedUntil, a.LastSignInAt))
                .ToSliceAsync(query.Page, query.PageSize, ct);
        }
    }
}
