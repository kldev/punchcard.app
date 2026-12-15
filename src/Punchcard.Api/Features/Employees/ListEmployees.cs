using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Employees;

/// <summary>
/// GET /api/employees?search=&amp;employed=true&amp;supervisorId=&amp;page=1&amp;pageSize=25: a slice of employees by
/// name. A manager and an owner read employees (docs/domain.md, Who may do what); anyone else gets 403 (51300).
/// </summary>
public static class ListEmployees
{
    /// <summary>The query string, checked by the built-in validation before the endpoint runs.</summary>
    public sealed class Request
    {
        /// <summary>Part of the name or the username, any case.</summary>
        [MaxLength(EmployeeColumns.Name)]
        public string? Search { get; init; }

        /// <summary>true: people who work here today; false: former ones; none: everybody.</summary>
        public bool? Employed { get; init; }

        /// <summary>Only the people who report to this employee.</summary>
        [Range(1, long.MaxValue)]
        public long? SupervisorId { get; init; }

        [Range(1, int.MaxValue)]
        public int? Page { get; init; }

        [Range(1, Slices.MaxPageSize)]
        public int? PageSize { get; init; }
    }

    public sealed record Response(
        long Id,
        string Name,
        long? SupervisorId,
        string? SupervisorName,
        DateOnly EmployedFrom,
        DateOnly? EmployedTo,
        bool Employed,
        long? AccountId,
        string? Username
    );

    public sealed record Query(string? Search, bool? Employed, long? SupervisorId, int? Page, int? PageSize)
        : IQuery<SliceResponse<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Employees.List, Endpoint)
            .RequireRole(AccountRole.Manager, AccountRole.Owner)
            .WithName(nameof(ListEmployees))
            .WithSummary("Get a slice of employees");

    private static async Task<Ok<SliceResponse<Response>>> Endpoint(
        [AsParameters] Request request,
        ISender sender,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await sender.Send(
                new Query(request.Search, request.Employed, request.SupervisorId, request.Page, request.PageSize),
                ct
            )
        );

    /// <summary>Reads the view app.employee_list; no transaction (TransactionBehavior lets queries through).</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, SliceResponse<Response>>
    {
        public async ValueTask<SliceResponse<Response>> Handle(Query query, CancellationToken ct)
        {
            var employees = db.Employees.Matching(query.Search).Employed(query.Employed);
            if (query.SupervisorId is { } supervisorId)
                employees = employees.Where(e => e.SupervisorId == supervisorId);

            // id last: a stable order, so no row moves between slices.
            return await employees
                .OrderBy(e => e.Name)
                .ThenBy(e => e.Id)
                .Select(e => new Response(
                    e.Id,
                    e.Name,
                    e.SupervisorId,
                    e.SupervisorName,
                    e.EmployedFrom,
                    e.EmployedTo,
                    e.Employed,
                    e.AccountId,
                    e.Username
                ))
                .ToSliceAsync(query.Page, query.PageSize, ct);
        }
    }
}
