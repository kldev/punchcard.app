using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;

namespace Punchcard.Api.Features.Months;

/// <summary>
/// POST /api/months/approve: the one who decides approves several sent months from the list at once
/// (docs/recording-hours.md, Deciding). Each month on its own, as <see cref="ApproveMonth"/> with its own transaction:
/// the correct ones are approved, the others are listed with the reason (51302 own month, 51403 not visible, 51304 not
/// the current supervisor, 51902 another status or version), and one refusal never undoes another approval. 1 to
/// <see cref="MaxMonths"/> months; one optional comment for all of them, a too long one refuses the whole request first
/// (400, 51044). 200 with both lists.
/// </summary>
public static class ApproveMonths
{
    public const int MaxMonths = 100;

    /// <summary>A month of the list with the version its row showed.</summary>
    public sealed record Item(
        [property: Required] long EmployeeId,
        [property: Required] DateOnly Month,
        byte[]? RowVersion
    );

    public sealed record Request(
        [property: Required, Length(1, MaxMonths)] IReadOnlyList<Item> Months,
        string? Comment = null
    );

    public sealed record Approved(long EmployeeId, DateOnly Month, string Status, byte[] RowVersion);

    public sealed record Refused(long EmployeeId, DateOnly Month, IReadOnlyList<Problem> Problems);

    public sealed record Response(IReadOnlyList<Approved> Approved, IReadOnlyList<Refused> Refused);

    /// <summary>Not a command: each month is a command of its own, in a transaction of its own.</summary>
    public sealed record Batch(long AccountId, IReadOnlyList<Item> Months, string? Comment) : IRequest<Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Months.ApproveMany, Endpoint)
            .WithName(nameof(ApproveMonths))
            .WithSummary("Approve several sent months");

    private static async Task<Ok<Response>> Endpoint(
        Request request,
        ICurrentPerson person,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Batch(person.UserId!.Value, request.Months, request.Comment), ct));

    internal sealed class Handler(ISender sender) : IRequestHandler<Batch, Response>
    {
        public async ValueTask<Response> Handle(Batch batch, CancellationToken ct)
        {
            var comment = MonthActions.CheckedComment(batch.Comment, required: false);
            var approved = new List<Approved>();
            var refused = new List<Refused>();
            foreach (var item in batch.Months)
            {
                var month = CompanyCalendar.MonthOf(item.Month);
                try
                {
                    var result = await sender.Send(
                        new ApproveMonth.Command(batch.AccountId, item.EmployeeId, month, item.RowVersion, comment),
                        ct
                    );
                    approved.Add(new Approved(item.EmployeeId, month, result.Status, result.RowVersion));
                }
                catch (RefusedException e)
                {
                    refused.Add(new Refused(item.EmployeeId, month, e.Problems));
                }
            }
            return new Response(approved, refused);
        }
    }
}
