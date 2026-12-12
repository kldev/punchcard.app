using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Accounts;

/// <summary>
/// GET /api/accounts?search=&amp;status=active&amp;status=disabled&amp;sort=username&amp;dir=asc&amp;page=1&amp;pageSize=25:
/// a slice of the accounts. Needs a session; every signed-in person sees every account (no roles yet).
/// </summary>
public static class ListAccounts
{
    public static class Statuses
    {
        public const string Active = "active";
        public const string Disabled = "disabled";
        public static readonly string[] All = [Active, Disabled];
    }

    public static class Sorts
    {
        public const string Username = "username";
        public const string LastSignInAt = "lastSignInAt";
    }

    public sealed class Query : IValidatableObject
    {
        /// <summary>Part of the username, any case.</summary>
        [MaxLength(100)]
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
                if (!Statuses.All.Contains(status))
                    yield return new ValidationResult(
                        $"The status '{status}' is not one of: {string.Join(", ", Statuses.All)}.",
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

    public static async Task<Ok<SliceResponse<Response>>> Handle(
        [AsParameters] Query query,
        ReadDbContext db,
        CancellationToken ct
    )
    {
        var accounts = db.Accounts;

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            accounts = accounts.Where(a => a.Username.Contains(search));
        }

        if (query.Status is { Length: > 0 } statuses)
            accounts = accounts.Where(a => statuses.Contains(a.Status));

        var desc = query.Dir == "desc";
        // id last: a stable order, so no row moves between slices.
        accounts = query.Sort switch
        {
            Sorts.LastSignInAt when desc => accounts.OrderByDescending(a => a.LastSignInAt).ThenBy(a => a.Id),
            Sorts.LastSignInAt => accounts.OrderBy(a => a.LastSignInAt).ThenBy(a => a.Id),
            _ when desc => accounts.OrderByDescending(a => a.Username).ThenBy(a => a.Id),
            _ => accounts.OrderBy(a => a.Username).ThenBy(a => a.Id),
        };

        var slice = await accounts
            .Select(a => new Response(a.Id, a.Username, a.Status, a.FailedAttempts, a.LockedUntil, a.LastSignInAt))
            .ToSliceAsync(query.Page, query.PageSize, ct);

        return TypedResults.Ok(slice);
    }

    public static IEndpointRouteBuilder MapListAccounts(this IEndpointRouteBuilder app)
    {
        app.MapGet(ApiEndpoints.Accounts, Handle).RequireSignedIn().WithName(nameof(ListAccounts)).WithTags("Accounts");
        return app;
    }
}
