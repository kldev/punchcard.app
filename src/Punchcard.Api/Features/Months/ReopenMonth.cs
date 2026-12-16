using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Months;

/// <summary>
/// POST /api/months/{employeeId}/{month}/reopen: an owner reopens an approved month (docs/domain-library.md, Month
/// action): approved -> returned, with a comment that says why; its hours change again and the person sends it once
/// more. Only an owner (403, 51300). The API refuses a missing comment (51042) or a too long one (51044) and one's own
/// month (403, 51302) first, in the order the procedure checks them again; the procedure also checks that the month
/// exists (404, 51403) and the status and version the owner saw (409, 51902). 200 with the new status and version.
/// </summary>
public static class ReopenMonth
{
    public sealed record Command(long AccountId, long EmployeeId, DateOnly Month, byte[]? RowVersion, string? Comment)
        : ICommand<MonthActions.Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Months.Reopen, Endpoint)
            .RequireCapability(Capability.ReopenMonth)
            .WithName(nameof(ReopenMonth))
            .WithSummary("Reopen an approved month");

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
            var comment = MonthActions.CheckedComment(command.Comment, required: true);
            await MonthActions.EnsureNotOwnAsync(read, command.AccountId, command.EmployeeId, ct);

            var version = await db.CallAsync(
                new MonthReopen(command.EmployeeId, month, command.RowVersion, comment),
                ct
            );
            return new MonthActions.Response(month, MonthStatus.Returned, version);
        }
    }
}
