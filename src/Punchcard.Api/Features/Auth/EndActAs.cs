using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Auth;

/// <summary>
/// DELETE /api/auth/act-as: the owner stops acting as another account and is themself from the next request on. A
/// session that acts as nobody stays as it is. 204; 401 without a session.
/// </summary>
public static class EndActAs
{
    public sealed record Command(long? SessionId) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapDelete(ApiEndpoints.Auth.ActAs, Endpoint)
            .RequireSignedIn()
            .WithName(nameof(EndActAs))
            .WithSummary("Stop acting as another account");

    private static async Task<NoContent> Endpoint(ICurrentPerson person, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(person.SessionId), ct);
        return TypedResults.NoContent();
    }

    /// <summary>Runs in the transaction of TransactionBehavior; @user_id is the account the session acts as.</summary>
    internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct) =>
            await db.CallAsync(new SessionActEnd(command.SessionId), ct);
    }
}
