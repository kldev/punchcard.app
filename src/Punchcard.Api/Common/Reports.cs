using System.Globalization;
using System.Text;
using Punchcard.Api.Errors;

namespace Punchcard.Api.Common;

/// <summary>
/// The period of a report (docs/domain-library.md, 51060): a first and a last day, both counted, the last not before the
/// first, at most 366 days; a week, a month or any dates.
/// </summary>
public sealed record Period(DateOnly From, DateOnly To)
{
    public const int MaxDays = 366;

    /// <summary>The period of a request, or 51060 (400) with every problem of it.</summary>
    public static Period Of(DateOnly? from, DateOnly? to)
    {
        var problems = new List<Problem>();
        if (from is null)
            problems.Add(new Problem(51060, "#/from", "A period has a first day."));
        if (to is null)
            problems.Add(new Problem(51060, "#/to", "A period has a last day."));
        if (from is { } f && to is { } t && (t < f || t.DayNumber - f.DayNumber + 1 > MaxDays))
            problems.Add(
                new Problem(51060, "#/to", $"The last day is not before the first one, at most {MaxDays} days on.")
            );
        return problems.Count > 0 ? throw new RefusedException(problems) : new Period(from!.Value, to!.Value);
    }
}

/// <summary>Hours of a report: all of them, and how many of them are in approved months and how many not yet (rule 12).</summary>
public sealed record ReportHours(decimal Hours, decimal Approved, decimal NotApproved)
{
    public static ReportHours Of(int minutes, int approvedMinutes) =>
        new(
            CellHours.FromMinutes(minutes),
            CellHours.FromMinutes(approvedMinutes),
            CellHours.FromMinutes(minutes - approvedMinutes)
        );
}

/// <summary>The formats of a report: JSON by default, or a CSV file to download (docs/domain.md, Reports).</summary>
public static class ReportFormat
{
    public const string Json = "json";
    public const string Csv = "csv";
}

/// <summary>
/// A CSV file of a report: RFC 4180 (comma, a field with a comma, a quote or a line break in quotes), UTF-8 with a BOM so
/// a spreadsheet reads Polish letters, numbers with a dot whatever the culture.
/// </summary>
public static class Csv
{
    public const string ContentType = "text/csv; charset=utf-8";

    public static byte[] Write(IEnumerable<string> header, IEnumerable<IEnumerable<object?>> rows)
    {
        var text = new StringBuilder();
        Line(text, header);
        foreach (var row in rows)
            Line(text, row.Select(Field));
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    /// <summary>The name of a report's file, such as my-hours_2026-10-01_2026-10-31.csv.</summary>
    public static string FileName(string report, Period period) =>
        $"{report}_{period.From:yyyy-MM-dd}_{period.To:yyyy-MM-dd}.csv";

    private static string Field(object? value) =>
        value switch
        {
            null => "",
            DateOnly day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            bool b => b ? "true" : "false",
            IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? "",
        };

    private static void Line(StringBuilder text, IEnumerable<string> fields)
    {
        text.AppendJoin(',', fields.Select(Quoted));
        text.Append("\r\n");
    }

    private static string Quoted(string field) =>
        field.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? $"\"{field.Replace("\"", "\"\"")}\"" : field;
}
