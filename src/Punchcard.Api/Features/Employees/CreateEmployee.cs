using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Employees;

/// <summary>
/// POST /api/employees: an owner adds an employee, without an account (docs/domain.md, Employee); the account is
/// created for them later with POST /api/accounts, or never. Refused: an empty name or an end of employment before its
/// start (400, 51054, all at once), a supervisor that does not exist (404, 51406); anyone but an owner gets 403 (51300).
/// </summary>
public static class CreateEmployee
{
    public sealed record Request(
        [property: Required, MaxLength(EmployeeColumns.Name)] string Name,
        [property: Required] DateOnly EmployedFrom,
        DateOnly? EmployedTo = null,
        long? SupervisorId = null
    );

    public sealed record Response(long Id, string Name);

    public sealed record Command(string Name, DateOnly EmployedFrom, DateOnly? EmployedTo, long? SupervisorId)
        : ICommand<Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Employees.Create, Endpoint)
            .RequireCapability(Capability.ManagePeople)
            .WithName(nameof(CreateEmployee))
            .WithSummary("Add an employee");

    private static async Task<Created<Response>> Endpoint(Request request, ISender sender, CancellationToken ct) =>
        TypedResults.Created(
            (string?)null,
            await sender.Send(
                new Command(request.Name, request.EmployedFrom, request.EmployedTo, request.SupervisorId),
                ct
            )
        );

    /// <summary>Runs in the transaction of TransactionBehavior.</summary>
    internal sealed class Handler(DbSession db) : ICommandHandler<Command, Response>
    {
        public async ValueTask<Response> Handle(Command command, CancellationToken ct)
        {
            var name = command.Name.Trim();
            var id = await db.CallAsync(
                new EmployeeCreate(name, command.EmployedFrom, command.EmployedTo, command.SupervisorId),
                ct
            );
            return new Response(id, name);
        }
    }
}
