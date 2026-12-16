using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Months;

/// <summary>
/// GET /api/my/months/{month}: the signed-in person's month (docs/domain.md, Month and comment): its status, the version
/// an action sends back, when the status last changed, all hours of the month and the comments in the order they were
/// added. A month without hours has no row yet: it is draft, without a version. Every role; only one's own month.
/// </summary>
public static class GetMyMonth
{
    /// <summary>A comment on a month; the action it came with, if any (<see cref="MonthAction"/>).</summary>
    public sealed record Comment(
        long AuthorAccountId,
        string AuthorName,
        string? Action,
        string Content,
        DateTime CreatedAt
    );

    public sealed record Response(
        DateOnly Month,
        string Status,
        byte[]? RowVersion,
        DateTime? StatusChangedAt,
        decimal Hours,
        IReadOnlyList<Comment> Comments
    );

    public sealed record Query(long AccountId, DateOnly Month) : IQuery<Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Months.Mine, Endpoint)
            .WithName(nameof(GetMyMonth))
            .WithSummary("Get my month of hours");

    private static async Task<Ok<Response>> Endpoint(
        DateOnly month,
        ICurrentPerson person,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Query(person.UserId!.Value, month), ct));

    /// <summary>The comments of a month, oldest first: the order they were added in.</summary>
    internal static async Task<IReadOnlyList<Comment>> CommentsAsync(
        ReadDbContext db,
        long monthId,
        CancellationToken ct
    ) =>
        await db
            .MonthComments.Where(c => c.MonthId == monthId)
            .OrderBy(c => c.Id)
            .Select(c => new Comment(c.AuthorAccountId, c.AuthorName, c.Action, c.Content, c.CreatedAt))
            .ToListAsync(ct);

    /// <summary>Reads the views; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, Response>
    {
        public async ValueTask<Response> Handle(Query query, CancellationToken ct)
        {
            var first = CompanyCalendar.MonthOf(query.Month);
            var month = await db
                .Months.Where(m => m.AccountId == query.AccountId && m.Month == first)
                .SingleOrDefaultAsync(ct);
            if (month is null)
                return new Response(first, MonthStatus.Draft, null, null, 0, []);

            return new Response(
                first,
                month.Status,
                month.RowVersion,
                month.StatusChangedAt,
                CellHours.FromMinutes(month.Minutes),
                await CommentsAsync(db, month.Id, ct)
            );
        }
    }
}
