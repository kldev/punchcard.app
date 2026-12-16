using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Audit;

/// <summary>
/// GET /api/audit/changes?table=app.projects&amp;changedBy=7&amp;from=2026-10-01&amp;to=2026-10-31&amp;page=1: a slice of
/// every change of an audited table (audit.change_log), the newest first: who, the owner who acted as them, the action
/// and, for an update, the columns it changed. Only an owner (manage_accounts, 403 51300).
/// </summary>
public static class ListAuditChanges
{
    /// <summary>
    /// The tables with an audit trigger (db/changelog/*/app.tr_*_audit.trigger.sql); a test checks this list against the
    /// triggers in the database.
    /// </summary>
    public static readonly string[] Tables =
    [
        "app.employees",
        "app.accounts",
        "app.account_roles",
        "app.projects",
        "app.assignments",
        "app.hours_entries",
        "app.months",
    ];

    public sealed class Request : AuditPeriod
    {
        /// <summary>One table, with its schema, such as app.projects.</summary>
        public string? Table { get; init; }

        /// <summary>The changes made by one account (also those an owner made acting as it).</summary>
        public long? ChangedBy { get; init; }

        public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            foreach (var problem in base.Validate(validationContext))
                yield return problem;
            if (Table is not null && !Tables.Contains(Table))
                yield return new ValidationResult(
                    $"The table '{Table}' is not one of: {string.Join(", ", Tables)}.",
                    [nameof(Table)]
                );
        }
    }

    public sealed record Response(
        long Id,
        DateTime ChangedAt,
        string Table,
        long RowId,
        string Action,
        long? ChangedBy,
        string? ChangedByUsername,
        string? ChangedByName,
        long? ActedBy,
        string? ActedByUsername,
        string? ActedByName,
        string? ChangedFields
    );

    public sealed record Query(Request Request) : IQuery<SliceResponse<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Audit.Changes, Endpoint)
            .WithName(nameof(ListAuditChanges))
            .WithSummary("Get a slice of every change of an audited table");

    private static async Task<Ok<SliceResponse<Response>>> Endpoint(
        [AsParameters] Request request,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Query(request), ct));

    /// <summary>Reads the view app.audit_change_list; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, SliceResponse<Response>>
    {
        public async ValueTask<SliceResponse<Response>> Handle(Query query, CancellationToken ct)
        {
            var r = query.Request;
            var changes = db.AuditChanges.AsQueryable();
            if (r.Table is { } table)
                changes = changes.Where(c => c.TableName == table);
            if (r.ChangedBy is { } by)
                changes = changes.Where(c => c.ChangedBy == by);
            if (r.StartUtc is { } start)
                changes = changes.Where(c => c.ChangedAt >= start);
            if (r.EndUtc is { } end)
                changes = changes.Where(c => c.ChangedAt < end);

            // id breaks ties of the same millisecond (one write changes several rows): a stable order between slices.
            return await changes
                .OrderByDescending(c => c.ChangedAt)
                .ThenByDescending(c => c.Id)
                .Select(c => new Response(
                    c.Id,
                    c.ChangedAt,
                    c.TableName,
                    c.RowId,
                    c.Action,
                    c.ChangedBy,
                    c.ChangedByUsername,
                    c.ChangedByName,
                    c.ActedBy,
                    c.ActedByUsername,
                    c.ActedByName,
                    c.ChangedFields
                ))
                .ToSliceAsync(r.Page, r.PageSize, ct);
        }
    }
}
