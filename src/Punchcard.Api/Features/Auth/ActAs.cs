using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Auth;

/// <summary>
/// POST /api/auth/act-as: an owner acts as another account in their session from the next request on (docs/domain.md,
/// Who may do what), with exactly its roles, until DELETE /api/auth/act-as. Any account but one's own, also a blocked one
/// or one whose employment ended, so an owner closes the month of somebody who left. The audit records the owner as
/// acted_by. Only an owner (403, 51300); not oneself (403, 51307); the account exists (404, 51405); a session that acts as
/// somebody already returns first (409, 51913). 204.
/// </summary>
public static class ActAs
{
    public sealed record Request(long AccountId);

    public sealed record Command(long? SessionId, long AccountId) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Auth.ActAs, Endpoint)
            .RequireSignedIn()
            .RequireCapability(Capability.ActAsEmployee)
            .WithName(nameof(ActAs))
            .WithSummary("Act as another account");

    private static async Task<NoContent> Endpoint(
        Request request,
        ICurrentPerson person,
        ISender sender,
        CancellationToken ct
    )
    {
        await sender.Send(new Command(person.SessionId, request.AccountId), ct);
        return TypedResults.NoContent();
    }

    /// <summary>Runs in the transaction of TransactionBehavior; the owner is @user_id.</summary>
    internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct) =>
            await db.CallAsync(new SessionActAs(command.SessionId, command.AccountId), ct);
    }
}
