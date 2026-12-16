using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Accounts;

/// <summary>
/// DELETE /api/accounts/{id}/roles/{role}: an owner takes a role from an account (docs/domain.md, Roles). Not having it
/// changes nothing, so the answer is 204 either way. Refused: an unknown role (400, 51055), employee, which every account
/// keeps (400, 51056), own roles (403, 51303), an account that does not exist (404, 51405), the last active owner
/// (409, 51905). The change works on the account's next request.
/// </summary>
public static class RemoveAccountRole
{
    public sealed record Command(long AccountId, string Role) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapDelete(ApiEndpoints.Accounts.Role, Endpoint)
            .RequireCapability(Capability.ManageAccounts)
            .WithName(nameof(RemoveAccountRole))
            .WithSummary("Take a role from an account");

    private static async Task<NoContent> Endpoint(long id, string role, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(id, role), ct);
        return TypedResults.NoContent();
    }

    /// <summary>Runs in the transaction of TransactionBehavior. True when the role was taken now.</summary>
    internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct)
        {
            AccountRole.EnsureKnown(command.Role);
            return await db.CallAsync(new AccountRoleRemove(command.AccountId, command.Role), ct);
        }
    }
}
