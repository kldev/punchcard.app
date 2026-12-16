using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Notifications;

/// <summary>
/// GET /api/my/notifications?page=1&amp;pageSize=25: the signed-in person's notifications, newest first (acting as
/// somebody: theirs). Read is when the person marked it; null, not yet.
/// </summary>
public static class ListMyNotifications
{
    public sealed class Request
    {
        [Range(1, int.MaxValue)]
        public int? Page { get; init; }

        [Range(1, Slices.MaxPageSize)]
        public int? PageSize { get; init; }
    }

    public sealed record Response(
        long Id,
        string Kind,
        string Title,
        string? Detail,
        string Link,
        DateTime CreatedAt,
        DateTime? ReadAt
    );

    public sealed record Query(int? Page, int? PageSize) : IQuery<SliceResponse<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Notifications.Mine, Endpoint)
            .WithName(nameof(ListMyNotifications))
            .WithSummary("Get a slice of my notifications");

    private static async Task<Ok<SliceResponse<Response>>> Endpoint(
        [AsParameters] Request request,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Query(request.Page, request.PageSize), ct));

    /// <summary>Reads the view app.notification_list; no transaction.</summary>
    internal sealed class Handler(ICurrentPerson person, ReadDbContext db)
        : IQueryHandler<Query, SliceResponse<Response>>
    {
        public async ValueTask<SliceResponse<Response>> Handle(Query query, CancellationToken ct)
        {
            var me = person.UserId!.Value;
            return await db
                .Notifications.Where(n => n.AccountId == me)
                .OrderByDescending(n => n.CreatedAt)
                .ThenByDescending(n => n.Id)
                .Select(n => new Response(n.Id, n.Kind, n.Title, n.Detail, n.Link, n.CreatedAt, n.ReadAt))
                .ToSliceAsync(query.Page, query.PageSize, ct);
        }
    }
}
