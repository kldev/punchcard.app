using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Features.Months;

/// <summary>
/// POST /api/my/months/{month}/take-back: the signed-in person takes back their sent month before anybody decided
/// (docs/domain-library.md, Month action): submitted -> draft, with an optional comment, so its hours can change again.
/// The API checks the comment first (400, 51044); the procedure checks it again, and the status and version the person
/// saw (409, 51902). 200 with the new status and version.
/// </summary>
public static class TakeBackMonth
{
    public sealed record Command(DateOnly Month, byte[]? RowVersion, string? Comment) : ICommand<MonthActions.Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Months.TakeBack, Endpoint)
            .WithName(nameof(TakeBackMonth))
            .WithSummary("Take back my sent month");

    private static async Task<Ok<MonthActions.Response>> Endpoint(
        DateOnly month,
        MonthActions.Request request,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Command(month, request.RowVersion, request.Comment), ct));

    /// <summary>Runs in the transaction of TransactionBehavior; the month is the person's own (@user_id).</summary>
    internal sealed class Handler(DbSession db) : ICommandHandler<Command, MonthActions.Response>
    {
        public async ValueTask<MonthActions.Response> Handle(Command command, CancellationToken ct)
        {
            var month = CompanyCalendar.MonthOf(command.Month);
            var comment = MonthActions.CheckedComment(command.Comment, required: false);

            var version = await db.CallAsync(new MonthTakeBack(month, command.RowVersion, comment), ct);
            return new MonthActions.Response(month, MonthStatus.Draft, version);
        }
    }
}
