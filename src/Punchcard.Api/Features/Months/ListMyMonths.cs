using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Months;

/// <summary>
/// GET /api/my/months?status=returned&amp;status=draft&amp;page=1&amp;pageSize=25: the signed-in person's own months
/// (docs/domain.md, Month and comment), newest first, each with its status, the version an action sends back, when the
/// status last changed, all hours and the days above 12 hours. Only months with a row: a month starts with its first
/// hours entry, so a month without hours is not listed (GET /api/my/months/{month} gives it as draft). Every role.
/// </summary>
public static class ListMyMonths
{
    public sealed class Request : IValidatableObject
    {
        /// <summary>Any of the statuses; none = all.</summary>
        public string[]? Status { get; init; }

        [Range(1, int.MaxValue)]
        public int? Page { get; init; }

        [Range(1, Slices.MaxPageSize)]
        public int? PageSize { get; init; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            foreach (var status in Status ?? [])
                if (!MonthStatus.All.Contains(status))
                    yield return new ValidationResult(
                        $"The status '{status}' is not one of: {string.Join(", ", MonthStatus.All)}.",
                        [nameof(Status)]
                    );
        }
    }

    public sealed record Response(
        DateOnly Month,
        string Status,
        byte[] RowVersion,
        DateTime StatusChangedAt,
        decimal Hours,
        int LongDays
    );

    public sealed record Query(long AccountId, IReadOnlyList<string> Statuses, int? Page, int? PageSize)
        : IQuery<SliceResponse<Response>>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapGet(ApiEndpoints.Months.MyList, Endpoint)
            .WithName(nameof(ListMyMonths))
            .WithSummary("Get a slice of my months");

    private static async Task<Ok<SliceResponse<Response>>> Endpoint(
        [AsParameters] Request request,
        ICurrentPerson person,
        ISender sender,
        CancellationToken ct
    ) =>
        TypedResults.Ok(
            await sender.Send(new Query(person.UserId!.Value, request.Status ?? [], request.Page, request.PageSize), ct)
        );

    /// <summary>Reads the view app.month_list; no transaction.</summary>
    internal sealed class Handler(ReadDbContext db) : IQueryHandler<Query, SliceResponse<Response>>
    {
        public async ValueTask<SliceResponse<Response>> Handle(Query query, CancellationToken ct)
        {
            var months = db.Months.Where(m => m.AccountId == query.AccountId);
            if (query.Statuses.Count > 0)
                months = months.Where(m => query.Statuses.Contains(m.Status));

            return await months
                .OrderByDescending(m => m.Month)
                .ThenBy(m => m.Id)
                .Select(m => new Response(
                    m.Month,
                    m.Status,
                    m.RowVersion,
                    m.StatusChangedAt,
                    m.Minutes / 60m,
                    m.LongDays
                ))
                .ToSliceAsync(query.Page, query.PageSize, ct);
        }
    }
}
