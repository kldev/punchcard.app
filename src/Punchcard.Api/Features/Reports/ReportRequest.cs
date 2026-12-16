using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;

namespace Punchcard.Api.Features.Reports;

/// <summary>
/// The query string of every report: the period (from, to: both days count; 51060 when missing or wrong) and the format,
/// json (default) or csv.
/// </summary>
public record ReportRequest
{
    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    [AllowedValues(null, ReportFormat.Json, ReportFormat.Csv)]
    public string? Format { get; init; }

    /// <summary>The answer in the format asked for: the response, or a CSV file named after the report and the period.</summary>
    internal Results<Ok<T>, FileContentHttpResult> Answer<T>(
        T response,
        Period period,
        string report,
        Func<T, byte[]> csv
    ) =>
        Format == ReportFormat.Csv
            ? TypedResults.File(csv(response), Csv.ContentType, Csv.FileName(report, period))
            : TypedResults.Ok(response);
}
