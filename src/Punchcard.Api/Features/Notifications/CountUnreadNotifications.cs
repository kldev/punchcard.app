using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Notifications;

/// <summary>
/// GET /api/my/notifications/unread: how many of the signed-in person's notifications are not read, for the bell. Its
/// own small read, so the page can ask it often without reading the list.
/// </summary>
public static class CountUnreadNotifications
{
    public sealed record Response(int Unread);

    public sealed record Query : IQuery<Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Notifications.Unread, Endpoint)
            .WithName(nameof(CountUnreadNotifications))
            .WithSummary("Count my unread notifications");

    private static async Task<Ok<Response>> Endpoint(ISender sender, CancellationToken ct) =>
        TypedResults.Ok(await sender.Send(new Query(), ct));

    /// <summary>Reads the view app.notification_list; no transaction.</summary>
    internal sealed class Handler(ICurrentPerson person, ReadDbContext db) : IQueryHandler<Query, Response>
    {
        public async ValueTask<Response> Handle(Query query, CancellationToken ct)
        {
            var me = person.UserId!.Value;
            return new(await db.Notifications.CountAsync(n => n.AccountId == me && n.ReadAt == null, ct));
        }
    }
}
