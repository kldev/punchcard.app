using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Projects;

/// <summary>
/// GET /api/projects/{code}: one project; the code in any case. A manager and an owner (403, 51300 for anyone else); a
/// project that does not exist is 404 (51401).
/// </summary>
public static class GetProject
{
    public sealed record Query(string Code) : IQuery<ListProjects.Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Projects.One, Endpoint)
            .RequireCapability(Capability.ManageProjects)
            .WithName(nameof(GetProject))
            .WithSummary("Get a project");

    private static async Task<Ok<ListProjects.Response>> Endpoint(string code, ISender sender, CancellationToken ct) =>
        TypedResults.Ok(await sender.Send(new Query(code), ct));

    /// <summary>Reads the view app.project_list; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, ListProjects.Response>
    {
        public async ValueTask<ListProjects.Response> Handle(Query query, CancellationToken ct)
        {
            var code = ProjectCode.OfRoute(query.Code);
            return await db
                .Projects.Where(p => p.Code == code)
                .Select(p => new ListProjects.Response(
                    p.Code,
                    p.Name,
                    p.Status,
                    p.StartsOn,
                    p.EndsOn,
                    p.PlannedMinutes == null ? null : p.PlannedMinutes / 60m,
                    p.Minutes / 60m,
                    p.PeopleNow
                ))
                .SingleOrDefaultAsync(ct)
                ?? throw new RefusedException([new Problem(51401, null, "The project does not exist.")]);
        }
    }
}
