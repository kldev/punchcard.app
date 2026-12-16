using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Projects;

/// <summary>
/// GET /api/projects?search=&amp;status=active&amp;status=planned&amp;page=1&amp;pageSize=25: a slice of projects by code.
/// A manager and an owner run projects (docs/domain.md, Who may do what); anyone else gets 403 (51300). Projects
/// without people are listed as any other. Each with its hours so far, of everybody, and how many people are assigned
/// today.
/// </summary>
public static class ListProjects
{
    /// <summary>The query string, checked by the built-in validation before the endpoint runs.</summary>
    public sealed class Request : IValidatableObject
    {
        /// <summary>Part of the code or the name, any case.</summary>
        [MaxLength(ProjectColumns.Name)]
        public string? Search { get; init; }

        /// <summary>Any of the statuses; none = all.</summary>
        public string[]? Status { get; init; }

        [Range(1, int.MaxValue)]
        public int? Page { get; init; }

        [Range(1, Slices.MaxPageSize)]
        public int? PageSize { get; init; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            foreach (var status in Status ?? [])
                if (!ProjectStatus.All.Contains(status))
                    yield return new ValidationResult(
                        $"The status '{status}' is not one of: {string.Join(", ", ProjectStatus.All)}.",
                        [nameof(Status)]
                    );
        }
    }

    public sealed record Response(
        string Code,
        string Name,
        string Status,
        DateOnly StartsOn,
        DateOnly? EndsOn,
        decimal? PlannedHours,
        decimal Hours,
        int PeopleNow
    );

    public sealed record Query(string? Search, IReadOnlyList<string> Statuses, int? Page, int? PageSize)
        : IQuery<SliceResponse<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Projects.List, Endpoint)
            .RequireCapability(Capability.ManageProjects)
            .WithName(nameof(ListProjects))
            .WithSummary("Get a slice of projects");

    private static async Task<Ok<SliceResponse<Response>>> Endpoint(
        [AsParameters] Request request,
        ISender sender,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await sender.Send(new Query(request.Search, request.Status ?? [], request.Page, request.PageSize), ct)
        );

    /// <summary>Reads the view app.project_list; no transaction (TransactionBehavior lets queries through).</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, SliceResponse<Response>>
    {
        public async ValueTask<SliceResponse<Response>> Handle(Query query, CancellationToken ct)
        {
            var projects = db.Projects.AsQueryable();
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var term = query.Search.Trim();
                projects = projects.Where(p => p.Code.Contains(term) || p.Name.Contains(term));
            }
            if (query.Statuses.Count > 0)
            {
                var codes = query.Statuses.ToArray();
                projects = projects.Where(p => codes.Contains(p.Status));
            }

            // The code is unique: a stable order, so no row moves between slices.
            return await projects
                .OrderBy(p => p.Code)
                .Select(p => new Response(
                    p.Code,
                    p.Name,
                    p.Status,
                    p.StartsOn,
                    p.EndsOn,
                    p.PlannedMinutes == null ? null : p.PlannedMinutes / 60m,
                    p.Minutes / 60m,
                    p.PeopleNow
                ))
                .ToSliceAsync(query.Page, query.PageSize, ct);
        }
    }
}
