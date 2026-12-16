using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Accounts;

/// <summary>
/// PUT /api/accounts/{id}/status: an owner blocks or unblocks an account (docs/domain.md, Account). Blocking ends its
/// open sessions at once. The same status again changes nothing; 204 either way. Refused: an unknown status (400,
/// 51058), one's own account (403, 51303), an account that does not exist (404, 51405), blocking the last active owner
/// (409, 51905); anyone but an owner gets 403 (51300).
/// </summary>
public static class ChangeAccountStatus
{
    public sealed record Request([property: Required] string Status);

    public sealed record Command(long AccountId, string Status) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Accounts.Status, Endpoint)
            .RequireCapability(Capability.ManageAccounts)
            .WithName(nameof(ChangeAccountStatus))
            .WithSummary("Block or unblock an account");

    private static async Task<NoContent> Endpoint(long id, Request request, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(id, request.Status), ct);
        return TypedResults.NoContent();
    }

    /// <summary>Runs in the transaction of TransactionBehavior. True when the status changed now.</summary>
    internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct)
        {
            AccountStatus.EnsureKnown(command.Status);
            return await db.CallAsync(new AccountStatusChange(command.AccountId, command.Status), ct);
        }
    }
}
