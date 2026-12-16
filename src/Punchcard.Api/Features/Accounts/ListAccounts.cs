using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Accounts;

/// <summary>
/// GET /api/accounts?search=&amp;status=active&amp;status=blocked&amp;sort=username&amp;dir=asc&amp;page=1&amp;pageSize=25:
/// a slice of the accounts with their sign-in state, employee
/// and roles (employee, manager, owner; the system account has no employee). An owner only (403, 51300): accounts are an owner's work.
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
        bool MustChangePassword,
        int FailedAttempts,
        DateTime? LockedUntil,
        DateTime? LastSignInAt,
        long? EmployeeId,
        IReadOnlyList<string> Roles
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
            .RequireCapability(Capability.ManageAccounts)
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
            var accounts = db.Accounts.Matching(query.Search).InStatus(query.Statuses);
            var sorted =
                query.Sort == Sorts.LastSignInAt
                    ? accounts.OrderBy(a => a.LastSignInAt, query.Descending)
                    : accounts.OrderBy(a => a.Username, query.Descending);

            // id last: a stable order, so no row moves between slices.
            return await sorted
                .ThenBy(a => a.Id)
                .Select(a => new Response(
                    a.Id,
                    a.Username,
                    a.Status,
                    a.MustChangePassword,
                    a.FailedAttempts,
                    a.LockedUntil,
                    a.LastSignInAt,
                    a.EmployeeId,
                    a.Roles == null ? Array.Empty<string>() : a.Roles.Split(',', StringSplitOptions.None)
                ))
                .ToSliceAsync(query.Page, query.PageSize, ct);
        }
    }
}
