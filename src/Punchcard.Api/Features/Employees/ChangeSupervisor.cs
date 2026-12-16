using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Employees;

/// <summary>
/// PUT /api/employees/{id}/supervisor: an owner sets who approves the employee's months; null puts the person at the top
/// (docs/domain.md, Employee). The same supervisor again changes nothing; 204 either way. Refused: an employee or a
/// supervisor that does not exist (404, 51404 / 51406), a supervisor who is the employee or reports to them, directly
/// or not (409, 51911); anyone but an owner gets 403 (51300).
/// </summary>
public static class ChangeSupervisor
{
    public sealed record Request(long? SupervisorId);

    public sealed record Command(long EmployeeId, long? SupervisorId) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Employees.Supervisor, Endpoint)
            .RequireCapability(Capability.ManagePeople)
            .WithName(nameof(ChangeSupervisor))
            .WithSummary("Change an employee's supervisor");

    private static async Task<NoContent> Endpoint(long id, Request request, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(id, request.SupervisorId), ct);
        return TypedResults.NoContent();
    }

    /// <summary>Runs in the transaction of TransactionBehavior. True when the supervisor changed now.</summary>
    internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct) =>
            await db.CallAsync(new EmployeeSupervisorChange(command.EmployeeId, command.SupervisorId), ct);
    }
}
