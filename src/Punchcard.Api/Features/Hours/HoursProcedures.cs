using System.Data;
using System.Text.Json;
using Dapper;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Features.Hours;

/// <summary>A cell as app.hours_week_save takes and gives it: minutes, the row version the page read (null: empty).</summary>
public sealed record HoursCell(string ProjectCode, DateOnly Day, int Minutes, string? Note, byte[]? RowVersion);

/// <summary>What a save of a week did: the week's cells after it, and how many entries it added, changed and removed.</summary>
public sealed record WeekSaved(IReadOnlyList<HoursCell> Cells, int Added, int Changed, int Removed)
{
    /// <summary>Every cell was as saved already: nothing was written.</summary>
    public bool NoChange => Added == 0 && Changed == 0 && Removed == 0;
}

/// <summary>app.hours_week_save: the changed cells of the signed-in person's week; the result is what the save did.</summary>
public sealed record HoursWeekSave(DateOnly Week, IReadOnlyList<HoursCell> Cells) : IProcedure<WeekSaved>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Name => "app.hours_week_save";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Date("week", Week)
            .Json("cells", Cells)
            .Output("saved", DbType.String, size: -1)
            .Output("added", DbType.Int32)
            .Output("changed", DbType.Int32)
            .Output("removed", DbType.Int32);

    public WeekSaved Result(DynamicParameters output) =>
        new(
            output.Get<string?>("saved") is { } json
                ? JsonSerializer.Deserialize<List<HoursCell>>(json, JsonOptions) ?? []
                : [],
            output.Get<int?>("added") ?? 0,
            output.Get<int?>("changed") ?? 0,
            output.Get<int?>("removed") ?? 0
        );
}
