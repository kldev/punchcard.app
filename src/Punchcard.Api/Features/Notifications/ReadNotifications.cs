using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Features.Notifications;

/// <summary>
/// PUT /api/my/notifications/{id}/read and PUT /api/my/notifications/read: the signed-in person marks one notification
/// read, or all of theirs. 204; 404 (51408) for one that is not theirs; 403 (51310) while an owner acts as the account.
/// </summary>
public static class ReadNotifications
{
    /// <summary>null: all of them.</summary>
    public sealed record Command(long? NotificationId) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group)
    {
        group
            .MapPut(ApiEndpoints.Notifications.Read, (long id, ISender sender, CancellationToken ct) =>
                Endpoint(id, sender, ct)
            )
            .WithName("ReadNotification")
            .WithSummary("Mark one of my notifications read");
        group
            .MapPut(ApiEndpoints.Notifications.ReadAll, (ISender sender, CancellationToken ct) =>
                Endpoint(null, sender, ct)
            )
            .WithName(nameof(ReadNotifications))
            .WithSummary("Mark all my notifications read");
    }

    private static async Task<NoContent> Endpoint(long? id, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(id), ct);
        return TypedResults.NoContent();
    }

    /// <summary>Runs in the transaction of TransactionBehavior.</summary>
    internal sealed class Handler(DbSession db, ICurrentPerson person) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct)
        {
            NotificationRules.NotActingAs(person);
            return await db.CallAsync(new NotificationRead(command.NotificationId), ct);
        }
    }
}
