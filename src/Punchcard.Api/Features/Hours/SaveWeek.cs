using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence;
using Punchcard.Api.Telemetry;

namespace Punchcard.Api.Features.Hours;

/// <summary>
/// PUT /api/my/weeks/{day}: saves the changed cells of the signed-in person's week, all or none (docs/domain.md,
/// Recording hours). A cell is the total of a project on a day, as typed; 0 clears it. Each cell carries the row version
/// the page read (none for an empty cell), so a cell changed elsewhere is not overwritten (409, 51906). An unchanged
/// cell writes nothing, so the same save twice changes nothing.
/// The API checks the request first, all problems at once (400): hours (51001), a cell twice (51002), the note (51003),
/// a future day (51004); then the procedure checks everything again with the stored data (51005–51009, 51901, 51906).
/// Every problem points at its cell, such as #/cells/2/hours. 200 with the week's cells and totals after the save.
/// </summary>
public static class SaveWeek
{
    public sealed record CellInput(
        [property: Required] string ProjectCode,
        [property: Required] DateOnly Day,
        [property: Required] decimal Hours,
        string? Note = null,
        byte[]? RowVersion = null
    );

    public sealed record Request([property: Required] IReadOnlyList<CellInput> Cells);

    public sealed record Cell(string ProjectCode, DateOnly Day, decimal Hours, string? Note, byte[]? RowVersion);

    public sealed record Response(
        DateOnly Week,
        IReadOnlyList<Cell> Cells,
        IReadOnlyList<GetWeek.Day> Days,
        decimal Total
    );

    public sealed record Command(DateOnly Day, IReadOnlyList<CellInput> Cells) : ICommand<Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Hours.Week, Endpoint)
            .WithName(nameof(SaveWeek))
            .WithSummary("Save my hours of a week");

    private static async Task<Ok<Response>> Endpoint(
        DateOnly day,
        Request request,
        ISender sender,
        CancellationToken ct
    ) => TypedResults.Ok(await sender.Send(new Command(day, request.Cells), ct));

    /// <summary>Runs in the transaction of TransactionBehavior; @user_id is the person, never taken from the request.</summary>
    internal sealed class Handler(DbSession db, TimeProvider time, PunchcardMetrics metrics)
        : ICommandHandler<Command, Response>
    {
        public async ValueTask<Response> Handle(Command command, CancellationToken ct)
        {
            var week = CompanyCalendar.WeekOf(command.Day);
            var today = CompanyCalendar.Today(time);
            var problems = new List<Problem>();
            var cells = new List<HoursCell>();
            var counts = command
                .Cells.GroupBy(c => (ProjectCode.Normalize(c.ProjectCode), c.Day))
                .ToDictionary(g => g.Key, g => g.Count());

            for (var i = 0; i < command.Cells.Count; i++)
            {
                var input = command.Cells[i];
                var code = ProjectCode.Normalize(input.ProjectCode);
                var minutes = CellHours.ToMinutes(input.Hours);
                var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();

                if (minutes is null)
                    problems.Add(CellHours.Invalid($"#/cells/{i}/hours"));
                if (counts[(code, input.Day)] > 1)
                    problems.Add(new Problem(51002, $"#/cells/{i}", "The cell is in the save more than once."));
                if (note?.Length > CellHours.MaxNote)
                    problems.Add(new Problem(51003, $"#/cells/{i}/note", "A note has at most 500 characters."));
                if (input.Day > today)
                    problems.Add(new Problem(51004, $"#/cells/{i}/day", "The day is in the future."));

                cells.Add(new HoursCell(code, input.Day, minutes ?? 0, note, input.RowVersion));
            }
            if (problems.Count > 0)
                throw new RefusedException(problems);

            var result = await db.CallAsync(new HoursWeekSave(week, cells), ct);
            metrics.HoursSaved(result.Added, result.Changed, result.Removed);
            var saved = result.Cells;
            return new Response(
                week,
                [
                    .. saved.Select(c => new Cell(
                        c.ProjectCode,
                        c.Day,
                        CellHours.FromMinutes(c.Minutes),
                        c.Note,
                        c.RowVersion
                    )),
                ],
                GetWeek.Days(week, saved.Select(c => (c.Day, c.Minutes))),
                CellHours.FromMinutes(saved.Sum(c => c.Minutes))
            );
        }
    }
}
