using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Features.Months;

/// <summary>
/// A comment on a month without an action (docs/domain.md, Month and comment), in any status; it changes nothing else:
/// <list type="bullet">
/// <item>POST /api/my/months/{month}/comments: the person on their own month (51404 for an account without an
/// employee);</item>
/// <item>POST /api/months/{employeeId}/{month}/comments: whoever may read that month - the person, their current
/// supervisor, a manager, an owner.</item>
/// </list>
/// 1 to 2000 characters, checked by the API first (400, 51044); a month without entries, or one the person may not see,
/// does not exist (404, 51403). 201 with the comment's id; it is read with the month, in the order of all comments.
/// </summary>
public static class CommentOnMonth
{
    public sealed record Request(string? Comment);

    public sealed record Response(long Id);

    /// <summary>EmployeeId null: one's own month.</summary>
    public sealed record Command(long? EmployeeId, DateOnly Month, string? Comment) : ICommand<Response>;

    internal static void Map(RouteGroupBuilder group)
    {
        group
            .MapPost(ApiEndpoints.Months.MyComments, MineEndpoint)
            .WithName("CommentOnMyMonth")
            .WithSummary("Comment on my month");
        group
            .MapPost(ApiEndpoints.Months.Comments, Endpoint)
            .WithName(nameof(CommentOnMonth))
            .WithSummary("Comment on a month of a person");
    }

    private static async Task<Created<Response>> MineEndpoint(
        DateOnly month,
        Request request,
        ISender sender,
        CancellationToken ct
    ) => Created(month, await sender.Send(new Command(null, month, request.Comment), ct));

    private static async Task<Created<Response>> Endpoint(
        long employeeId,
        DateOnly month,
        Request request,
        ISender sender,
        CancellationToken ct
    ) => Created(month, await sender.Send(new Command(employeeId, month, request.Comment), ct), employeeId);

    private static Created<Response> Created(DateOnly month, Response response, long? employeeId = null) =>
        TypedResults.Created(
            employeeId is { } id ? ApiEndpoints.Months.OneOf(id, month) : ApiEndpoints.Months.MineOf(month),
            response
        );

    /// <summary>Runs in the transaction of TransactionBehavior; the author is @user_id.</summary>
    internal sealed class Handler(DbSession db) : ICommandHandler<Command, Response>
    {
        public async ValueTask<Response> Handle(Command command, CancellationToken ct)
        {
            var comment = MonthComment.Normalize(command.Comment);
            if (MonthComment.CheckAlone(comment) is { } problem)
                throw new RefusedException([problem]);

            var id = await db.CallAsync(
                new MonthCommentAdd(command.EmployeeId, CompanyCalendar.MonthOf(command.Month), comment),
                ct
            );
            return new Response(id);
        }
    }
}
