using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Features.Employees;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.People;

/// <summary>
/// GET /api/people?search=&amp;page=1&amp;pageSize=50: a slice of the employees by name, each with their account (null:
/// none), in the shapes of GET /api/employees and GET /api/accounts. The search takes part of the name or the username.
/// The system account has no employee and is not here.
/// </summary>
public static class ListPeople
{
    public sealed class Request
    {
        /// <summary>Part of the name or the username, any case.</summary>
        [MaxLength(EmployeeColumns.Name)]
        public string? Search { get; init; }

        [Range(1, int.MaxValue)]
        public int? Page { get; init; }

        [Range(1, Slices.MaxPageSize)]
        public int? PageSize { get; init; }
    }

    public sealed record Response(ListEmployees.Response Employee, ListAccounts.Response? Account);

    public sealed record Query(string? Search, int? Page, int? PageSize) : IQuery<SliceResponse<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.People.List, Endpoint)
            .WithName(nameof(ListPeople))
            .WithSummary("Get a slice of people with their accounts");

    private static async Task<Ok<SliceResponse<Response>>> Endpoint(
        [AsParameters] Request request,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Query(request.Search, request.Page, request.PageSize), ct));

    /// <summary>Reads the view app.people_list; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, SliceResponse<Response>>
    {
        public async ValueTask<SliceResponse<Response>> Handle(Query query, CancellationToken ct)
        {
            var people = db.People.AsQueryable();
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var term = query.Search.Trim();
                people = people.Where(p => p.Name.Contains(term) || (p.Username != null && p.Username.Contains(term)));
            }

            // id last: a stable order, so no row moves between slices. The rows are read as they are and shaped here.
            var slice = await people
                .OrderBy(p => p.Name)
                .ThenBy(p => p.Id)
                .ToSliceAsync(query.Page, query.PageSize, ct);
            return new SliceResponse<Response>([.. slice.Content.Select(Shape)], slice.HasMore);
        }

        private static Response Shape(PersonRow p) =>
            new(
                new ListEmployees.Response(
                    p.Id,
                    p.Name,
                    p.SupervisorId,
                    p.SupervisorName,
                    p.EmployedFrom,
                    p.EmployedTo,
                    p.Employed,
                    p.AccountId,
                    p.Username
                ),
                p.AccountId == null
                    ? null
                    : new ListAccounts.Response(
                        p.AccountId.Value,
                        p.Username!,
                        p.AccountStatus!,
                        p.MustChangePassword ?? false,
                        p.FailedAttempts ?? 0,
                        p.LockedUntil,
                        p.LastSignInAt,
                        p.Id,
                        p.Roles == null ? Array.Empty<string>() : p.Roles.Split(',', StringSplitOptions.None)
                    )
            );
    }
}
