using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Employees;

/// <summary>
/// PUT /api/employees/{id}/name: an owner changes an employee's name (docs/domain.md, Employee). The same name again
/// changes nothing; the answer is 204 either way. Refused: an empty name (400, 51054), an employee that does not exist
/// (404, 51404); anyone but an owner gets 403 (51300).
/// </summary>
public static class RenameEmployee
{
    public sealed record Request([property: Required, MaxLength(EmployeeColumns.Name)] string Name);

    public sealed record Command(long EmployeeId, string Name) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Employees.Name, Endpoint)
            .RequireCapability(Capability.ManagePeople)
            .WithName(nameof(RenameEmployee))
            .WithSummary("Change an employee's name");

    private static async Task<NoContent> Endpoint(long id, Request request, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(id, request.Name), ct);
        return TypedResults.NoContent();
    }

    /// <summary>Runs in the transaction of TransactionBehavior. True when the name changed now.</summary>
    internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct) =>
            await db.CallAsync(new EmployeeRename(command.EmployeeId, command.Name.Trim()), ct);
    }
}
