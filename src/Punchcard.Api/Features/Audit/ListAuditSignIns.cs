using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Audit;

/// <summary>
/// GET /api/audit/sign-ins?result=unknown_user&amp;accountId=7&amp;from=2026-10-01&amp;to=2026-10-31&amp;page=1: a slice of
/// every sign-in attempt, the newest first, also those with an unknown username (no account, and never the typed text).
/// Only an owner (manage_accounts, 403 51300). An account that does not exist gives an empty list, as a filter does.
/// </summary>
public static class ListAuditSignIns
{
    public sealed class Request : AuditPeriod
    {
        /// <summary>Any of the results; none = all.</summary>
        public string[]? Result { get; init; }

        /// <summary>The attempts of one account.</summary>
        public long? AccountId { get; init; }

        public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            foreach (var problem in base.Validate(validationContext))
                yield return problem;
            foreach (var result in Result ?? [])
                if (!SignInResult.All.Contains(result))
                    yield return new ValidationResult(
                        $"The result '{result}' is not one of: {string.Join(", ", SignInResult.All)}.",
                        [nameof(Result)]
                    );
        }
    }

    /// <summary>Username and employee name are null for an unknown username; the employee name also for an account without one.</summary>
    public sealed record Response(
        long Id,
        DateTime AttemptedAt,
        string Result,
        long? AccountId,
        string? Username,
        string? EmployeeName,
        DateTime? LockedUntil,
        string? IpAddress,
        string? UserAgent
    );

    public sealed record Query(Request Request) : IQuery<SliceResponse<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Audit.SignIns, Endpoint)
            .WithName(nameof(ListAuditSignIns))
            .WithSummary("Get a slice of every sign-in attempt");

    private static async Task<Ok<SliceResponse<Response>>> Endpoint(
        [AsParameters] Request request,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Query(request), ct));

    /// <summary>Reads the view app.audit_sign_in_list; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, SliceResponse<Response>>
    {
        public async ValueTask<SliceResponse<Response>> Handle(Query query, CancellationToken ct)
        {
            var r = query.Request;
            var attempts = db.AuditSignIns.AsQueryable();
            if (r.Result is { Length: > 0 } results)
                attempts = attempts.Where(s => results.Contains(s.Result));
            if (r.AccountId is { } account)
                attempts = attempts.Where(s => s.AccountId == account);
            if (r.StartUtc is { } start)
                attempts = attempts.Where(s => s.AttemptedAt >= start);
            if (r.EndUtc is { } end)
                attempts = attempts.Where(s => s.AttemptedAt < end);

            // id breaks ties of the same millisecond: a stable order, so no row moves between slices.
            return await attempts
                .OrderByDescending(s => s.AttemptedAt)
                .ThenByDescending(s => s.Id)
                .Select(s => new Response(
                    s.Id,
                    s.AttemptedAt,
                    s.Result,
                    s.AccountId,
                    s.Username,
                    s.EmployeeName,
                    s.LockedUntil,
                    s.IpAddress,
                    s.UserAgent
                ))
                .ToSliceAsync(r.Page, r.PageSize, ct);
        }
    }
}
