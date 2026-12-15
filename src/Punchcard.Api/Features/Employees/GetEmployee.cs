using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Employees;

/// <summary>
/// GET /api/employees/{id}: one employee with the supervisor and the account, if any. A manager and an owner read
/// employees (403, 51300 for anyone else); an employee that does not exist is 404 (51404).
/// </summary>
public static class GetEmployee
{
    public sealed record Query(long Id) : IQuery<ListEmployees.Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Employees.One, Endpoint)
            .RequireRole(AccountRole.Manager, AccountRole.Owner)
            .WithName(nameof(GetEmployee))
            .WithSummary("Get an employee");

    private static async Task<Ok<ListEmployees.Response>> Endpoint(long id, ISender sender, CancellationToken ct) =>
        TypedResults.Ok(await sender.Send(new Query(id), ct));

    /// <summary>Reads the view app.employee_list; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, ListEmployees.Response>
    {
        public async ValueTask<ListEmployees.Response> Handle(Query query, CancellationToken ct) =>
            await db
                .Employees.WithId(query.Id)
                .Select(e => new ListEmployees.Response(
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
                .SingleOrDefaultAsync(ct)
            ?? throw new RefusedException([new Problem(51404, null, "The employee does not exist.")]);
    }
}
