using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Assignments;

/// <summary>
/// GET /api/assignments?project=PRJ-07&amp;employeeId=12&amp;on=2026-12-15&amp;page=1&amp;pageSize=25: a slice of assignments
/// by project and first day. A manager and an owner plan who works on what (403, 51300 for anyone else). <c>on</c> keeps
/// those that cover the day.
/// </summary>
public static class ListAssignments
{
    public sealed class Request
    {
        /// <summary>The code of the project, any case.</summary>
        [MaxLength(ProjectColumns.Code)]
        public string? Project { get; init; }

        public long? EmployeeId { get; init; }

        public DateOnly? On { get; init; }

        [Range(1, int.MaxValue)]
        public int? Page { get; init; }

        [Range(1, Slices.MaxPageSize)]
        public int? PageSize { get; init; }
    }

    public sealed record Response(
        long Id,
        long EmployeeId,
        string EmployeeName,
        string ProjectCode,
        string ProjectName,
        string ProjectStatus,
        DateOnly From,
        DateOnly? To
    );

    public sealed record Query(string? Project, long? EmployeeId, DateOnly? On, int? Page, int? PageSize)
        : IQuery<SliceResponse<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Assignments.List, Endpoint)
            .RequireRole(AccountRole.Manager, AccountRole.Owner)
            .WithName(nameof(ListAssignments))
            .WithSummary("Get a slice of assignments");

    private static async Task<Ok<SliceResponse<Response>>> Endpoint(
        [AsParameters] Request request,
        ISender sender,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await sender.Send(
                new Query(request.Project, request.EmployeeId, request.On, request.Page, request.PageSize),
                ct
            )
        );

    /// <summary>The columns of an answer, the same in every read of assignments.</summary>
    internal static IQueryable<Response> AsResponses(this IQueryable<AssignmentRow> assignments) =>
        assignments.Select(a => new Response(
            a.Id,
            a.EmployeeId,
            a.EmployeeName,
            a.ProjectCode,
            a.ProjectName,
            a.ProjectStatus,
            a.From,
            a.To
        ));

    /// <summary>Reads the view app.assignment_list; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, SliceResponse<Response>>
    {
        public async ValueTask<SliceResponse<Response>> Handle(Query query, CancellationToken ct)
        {
            var assignments = db.Assignments.On(query.On);
            if (!string.IsNullOrWhiteSpace(query.Project))
            {
                var code = ProjectCode.Normalize(query.Project);
                assignments = assignments.Where(a => a.ProjectCode == code);
            }
            if (query.EmployeeId is { } employeeId)
                assignments = assignments.Where(a => a.EmployeeId == employeeId);

            return await assignments.InOrder().AsResponses().ToSliceAsync(query.Page, query.PageSize, ct);
        }
    }
}
