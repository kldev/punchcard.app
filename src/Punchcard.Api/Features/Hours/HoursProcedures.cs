using System.Data;
using System.Text.Json;
using Dapper;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Features.Hours;

/// <summary>A cell as app.hours_week_save takes and gives it: minutes, the row version the page read (null: empty).</summary>
public sealed record HoursCell(string ProjectCode, DateOnly Day, int Minutes, string? Note, byte[]? RowVersion);

/// <summary>app.hours_week_save: the changed cells of the signed-in person's week; the result is the week's cells after it.</summary>
public sealed record HoursWeekSave(DateOnly Week, IReadOnlyList<HoursCell> Cells) : IProcedure<IReadOnlyList<HoursCell>>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string Name => "app.hours_week_save";

    public DynamicParameters Parameters() =>
        new DynamicParameters().Date("week", Week).Json("cells", Cells).Output("saved", DbType.String, size: -1);

    public IReadOnlyList<HoursCell> Result(DynamicParameters output) =>
        output.Get<string?>("saved") is { } json
            ? JsonSerializer.Deserialize<List<HoursCell>>(json, JsonOptions) ?? []
            : [];
}
