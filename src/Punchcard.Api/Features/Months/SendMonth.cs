using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Features.Months;

/// <summary>
/// POST /api/my/months/{month}/send: the signed-in person sends their month for a decision (docs/recording-hours.md,
/// Sending a month): draft or returned -> submitted, with an optional comment, from the month's last day in Poland on.
/// The API checks the day (51040) and the comment (51044) first, all at once (400); the procedure checks them again, and
/// the status and version the person saw (409, 51902) and that the month has hours (400, 51041). 200 with the new status
/// and version. From then on the hours of the month do not change.
/// </summary>
public static class SendMonth
{
    public sealed record Command(DateOnly Month, byte[]? RowVersion, string? Comment) : ICommand<MonthActions.Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Months.Send, Endpoint)
            .WithName(nameof(SendMonth))
            .WithSummary("Send my month for a decision");

    private static async Task<Ok<MonthActions.Response>> Endpoint(
        DateOnly month,
        MonthActions.Request request,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Command(month, request.RowVersion, request.Comment), ct));

    /// <summary>51040 when the month's last day is still ahead, in Poland; null from that day on.</summary>
    internal static Problem? TooEarly(DateOnly month, DateOnly today)
    {
        var last = CompanyCalendar.MonthOf(month).AddMonths(1).AddDays(-1);
        return today < last
            ? new Problem(51040, null, $"A month is sent on its last day or later: from {last:yyyy-MM-dd}.")
            : null;
    }

    /// <summary>Runs in the transaction of TransactionBehavior; the month is the person's own (@user_id).</summary>
    internal sealed class Handler(DbSession db, TimeProvider time) : ICommandHandler<Command, MonthActions.Response>
    {
        public async ValueTask<MonthActions.Response> Handle(Command command, CancellationToken ct)
        {
            var month = CompanyCalendar.MonthOf(command.Month);
            var comment = MonthActions.CheckedComment(
                command.Comment,
                required: false,
                TooEarly(month, CompanyCalendar.Today(time)) is { } early ? [early] : []
            );

            var version = await db.CallAsync(new MonthSend(month, command.RowVersion, comment), ct);
            return new MonthActions.Response(month, MonthStatus.Submitted, version);
        }
    }
}
