using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Employees;

/// <summary>
/// PUT /api/employees/{id}/employment: an owner sets the first and the last day of employment; no last day while the
/// person works here (docs/domain.md, Employee). Ending employment blocks the account from the day after the last day:
/// signing in is refused and open sessions end. The same dates again change nothing; 204 either way. Refused: an end
/// before the start (400, 51054), an employee that does not exist (404, 51404); anyone but an owner gets 403 (51300).
/// </summary>
public static class ChangeEmployment
{
    public sealed record Request([property: Required] DateOnly EmployedFrom, DateOnly? EmployedTo = null);

    public sealed record Command(long EmployeeId, DateOnly EmployedFrom, DateOnly? EmployedTo) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Employees.Employment, Endpoint)
            .RequireCapability(Capability.ManagePeople)
            .WithName(nameof(ChangeEmployment))
            .WithSummary("Change the dates of an employee's employment");

    private static async Task<NoContent> Endpoint(long id, Request request, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(id, request.EmployedFrom, request.EmployedTo), ct);
        return TypedResults.NoContent();
    }

    /// <summary>Runs in the transaction of TransactionBehavior. True when the dates changed now.</summary>
    internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct) =>
            await db.CallAsync(
                new EmployeeEmploymentChange(command.EmployeeId, command.EmployedFrom, command.EmployedTo),
                ct
            );
    }
}
