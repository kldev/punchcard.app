using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Auth;

/// <summary>
/// GET /api/auth/me: the signed-in account, its roles and what they allow (<see cref="Capability"/>, the page builds its
/// menu from them), whether somebody reports to it (then it reads and decides their months), whether it must change a
/// temporary password first (then this still answers, with no capability), and the owner acting as it in this session
/// (POST /api/auth/act-as; null otherwise), and the person of the account (name, employment, supervisor, their people;
/// null for an account without an employee, such as the system account); 401 without a session.
/// </summary>
public static class Me
{
    /// <summary>The owner who acts as the account.</summary>
    public sealed record ActedBy(long Id, string Username);

    /// <summary>
    /// The person of the account, kept by the owners: their name, employment, supervisor (null: an owner approves their
    /// months) and the people who report to them now.
    /// </summary>
    public sealed record Employee(
        long Id,
        string Name,
        DateOnly EmployedFrom,
        DateOnly? EmployedTo,
        string? SupervisorName,
        IReadOnlyList<string> People
    );

    public sealed record Response(
        long Id,
        string Username,
        IReadOnlyList<string> Roles,
        bool MustChangePassword,
        IReadOnlyList<string> Capabilities,
        bool HasPeople,
        ActedBy? ActedBy,
        Employee? Person
    );

    /// <summary>The account of the session (ICurrentPerson); null when it no longer exists.</summary>
    public sealed record Query : IQuery<Response?>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Auth.Me, Endpoint)
            .RequireSignedIn()
            .AllowedBeforePasswordChange()
            .WithName(nameof(Me))
            .WithSummary("Get the signed-in account");

    private static async Task<Results<Ok<Response>, NotFound>> Endpoint(ISender sender, CancellationToken ct) =>
        await sender.Send(new Query(), ct) is { } account ? TypedResults.Ok(account) : TypedResults.NotFound();

    internal sealed class Handler(ICurrentPerson person, ReadDbContext db) : IQueryHandler<Query, Response?>
    {
        public async ValueTask<Response?> Handle(Query query, CancellationToken ct)
        {
            var account = await db
                .Accounts.WithId(person.UserId)
                .Select(a => new { a.Id, a.Username })
                .SingleOrDefaultAsync(ct);
            if (account is null)
                return null;

            var actedBy = person.ActedBy is null
                ? null
                : await db
                    .Accounts.WithId(person.ActedBy)
                    .Select(a => new ActedBy(a.Id, a.Username))
                    .SingleOrDefaultAsync(ct);
            // Until a temporary password is changed nothing else is allowed (51306): no capability, no people.
            var allowed = !person.MustChangePassword;
            var employeeId = await db.EmployeeOfAsync(account.Id, ct);
            var hasPeople =
                allowed && employeeId is not null && await db.Employees.AnyAsync(e => e.SupervisorId == employeeId, ct);
            var employee = employeeId is null
                ? null
                : await db
                    .Employees.Where(e => e.Id == employeeId)
                    .Select(e => new Employee(
                        e.Id,
                        e.Name,
                        e.EmployedFrom,
                        e.EmployedTo,
                        e.SupervisorName,
                        Array.Empty<string>()
                    ))
                    .SingleOrDefaultAsync(ct);
            if (employee is not null && hasPeople)
                employee = employee with
                {
                    People = await db
                        .Employees.Where(e => e.SupervisorId == employeeId && e.Employed)
                        .OrderBy(e => e.Name)
                        .Select(e => e.Name)
                        .ToListAsync(ct),
                };

            // The roles come with the session, as they are on this request.
            return new Response(
                account.Id,
                account.Username,
                person.Roles,
                person.MustChangePassword,
                allowed ? Capability.Of(person.Roles) : [],
                hasPeople,
                actedBy,
                employee
            );
        }
    }
}
