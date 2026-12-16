using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Features.Notifications;

/// <summary>
/// DELETE /api/my/notifications/{id} and DELETE /api/my/notifications: the signed-in person deletes one notification,
/// or all of theirs, for good. 204; 404 (51408) for one that is not theirs; 403 (51310) while an owner acts as the
/// account.
/// </summary>
public static class DeleteNotifications
{
    /// <summary>null: all of them.</summary>
    public sealed record Command(long? NotificationId) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group)
    {
        group
            .MapDelete(ApiEndpoints.Notifications.One, (long id, ISender sender, CancellationToken ct) =>
                Endpoint(id, sender, ct)
            )
            .WithName("DeleteNotification")
            .WithSummary("Delete one of my notifications");
        group
            .MapDelete(ApiEndpoints.Notifications.Mine, (ISender sender, CancellationToken ct) =>
                Endpoint(null, sender, ct)
            )
            .WithName(nameof(DeleteNotifications))
            .WithSummary("Delete all my notifications");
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
            return await db.CallAsync(new NotificationDelete(command.NotificationId), ct);
        }
    }
}
