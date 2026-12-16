using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Employees;

/// <summary>
/// GET /api/employees/suggestions?search=&amp;employed=true: the suggestions of a field that picks an employee, such as
/// a supervisor. At most <see cref="Suggestions.Top"/> by name: without a search the first ones, the rest are found by
/// typing part of the name or the username. Label the name, SubTitle the username. A manager and an owner (403, 51300).
/// </summary>
public static class SuggestEmployees
{
    public sealed class Request
    {
        /// <summary>Part of the name or the username, any case.</summary>
        [MaxLength(EmployeeColumns.Name)]
        public string? Search { get; init; }

        /// <summary>true: people who work here today; false: former ones; none: everybody.</summary>
        public bool? Employed { get; init; }
    }

    public sealed record Query(string? Search, bool? Employed) : IQuery<IReadOnlyList<Suggestion>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Employees.Suggestions, Endpoint)
            .RequireCapability(Capability.ReadPeople)
            .WithName(nameof(SuggestEmployees))
            .WithSummary("Suggest employees for a search field");

    private static async Task<Ok<IReadOnlyList<Suggestion>>> Endpoint(
        [AsParameters] Request request,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Query(request.Search, request.Employed), ct));

    /// <summary>Reads the view app.employee_list; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, IReadOnlyList<Suggestion>>
    {
        public async ValueTask<IReadOnlyList<Suggestion>> Handle(Query query, CancellationToken ct)
        {
            var found = await db
                .Employees.Matching(query.Search)
                .Employed(query.Employed)
                .OrderBy(e => e.Name)
                .ThenBy(e => e.Id)
                .Take(Suggestions.Top)
                .Select(e => new
                {
                    e.Id,
                    e.Name,
                    e.Username,
                })
                .ToListAsync(ct);
            return [.. found.Select(e => new Suggestion(e.Id.ToString(), e.Name, e.Username))];
        }
    }
}
