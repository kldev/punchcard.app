using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Months;

/// <summary>
/// POST /api/months/{employeeId}/{month}/approve: the one who decides approves a sent month (docs/recording-hours.md,
/// Deciding): submitted -> approved, with an optional comment. The API refuses a too long comment (400, 51044) and one's
/// own month (403, 51302) first, in the order the procedure checks them again; the procedure also checks that the month
/// exists and is visible (404, 51403), that the person is its current supervisor or an owner for people without one
/// (403, 51304), and the status and version they saw (409, 51902). 200 with the new status and version.
/// </summary>
public static class ApproveMonth
{
    public sealed record Command(long AccountId, long EmployeeId, DateOnly Month, byte[]? RowVersion, string? Comment)
        : ICommand<MonthActions.Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Months.Approve, Endpoint)
            .WithName(nameof(ApproveMonth))
            .WithSummary("Approve a sent month");

    private static async Task<Ok<MonthActions.Response>> Endpoint(
        long employeeId,
        DateOnly month,
        MonthActions.Request request,
        ICurrentPerson person,
        ISender sender,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await sender.Send(
                new Command(person.UserId!.Value, employeeId, month, request.RowVersion, request.Comment),
                ct
            )
        );

    /// <summary>Runs in the transaction of TransactionBehavior; the one who decides is @user_id.</summary>
    internal sealed class Handler(DbSession db, ReadDbContext read) : ICommandHandler<Command, MonthActions.Response>
    {
        public async ValueTask<MonthActions.Response> Handle(Command command, CancellationToken ct)
        {
            var month = CompanyCalendar.MonthOf(command.Month);
            var comment = MonthActions.CheckedComment(command.Comment, required: false);
            await MonthActions.EnsureNotOwnAsync(read, command.AccountId, command.EmployeeId, ct);

            var version = await db.CallAsync(
                new MonthApprove(command.EmployeeId, month, command.RowVersion, comment),
                ct
            );
            return new MonthActions.Response(month, MonthStatus.Approved, version);
        }
    }
}
