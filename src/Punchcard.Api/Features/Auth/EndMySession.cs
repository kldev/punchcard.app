using Dapper;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

/// <summary>
/// DELETE /api/my/sessions/{id}: the signed-in person signs one of their browsers out (this one too, like sign-out).
/// 204; 404 (51407) for a session that is not theirs or already ended; 403 (51309) while an owner acts as the account;
/// 401 without a session.
/// </summary>
public static class EndMySession
{
    public sealed record Command(long SessionId) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapDelete(ApiEndpoints.Auth.MySession, Endpoint)
            .RequireSignedIn()
            .WithName(nameof(EndMySession))
            .WithSummary("End one of my sessions");

    private static async Task<NoContent> Endpoint(long id, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(id), ct);
        return TypedResults.NoContent();
    }

    /// <summary>Runs in the transaction of TransactionBehavior.</summary>
    internal sealed class Handler(DbSession db, ICurrentPerson person) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct)
        {
            if (person.ActedBy is not null)
                throw new RefusedException([new Problem(51309, null, "Acting as somebody, nobody ends sessions.")]);
            return await db.CallAsync(new SessionEndOwn(command.SessionId), ct);
        }
    }
}

/// <summary>app.session_end_own: ends one session of @user_id.</summary>
public sealed record SessionEndOwn(long SessionId) : IProcedure<bool>
{
    public string Name => "app.session_end_own";

    public DynamicParameters Parameters() => new DynamicParameters().Id("session_id", SessionId);

    public bool Result(DynamicParameters output) => true;
}
