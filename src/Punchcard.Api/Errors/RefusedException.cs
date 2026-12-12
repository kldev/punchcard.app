namespace Punchcard.Api.Errors;

public sealed record Problem(int Number, string? Pointer, string Detail);

/// <summary>All problems of one request; the API turns it into ProblemDetails with the status of the range.</summary>
public sealed class RefusedException(IReadOnlyList<Problem> problems) : Exception(problems[0].Detail)
{
    /// <summary>The ranges of refusal numbers (db/changelog/2026/errors.md): the one place that knows them.</summary>
    private static readonly (int First, int Last, int Status, string Title)[] Ranges =
    [
        (51000, 51299, StatusCodes.Status400BadRequest, "The request is not valid."),
        (51300, 51399, StatusCodes.Status403Forbidden, "Not allowed."),
        (51400, 51499, StatusCodes.Status404NotFound, "Not found."),
        (51900, 51999, StatusCodes.Status409Conflict, "Conflict with the stored data."),
    ];

    public IReadOnlyList<Problem> Problems { get; } = problems;

    public int Status => Range(Problems[0].Number).Status;

    public string Title => Range(Problems[0].Number).Title;

    /// <summary>A number a procedure refuses with; any other number is an error (500).</summary>
    public static bool IsRefusal(int number) => number >= Ranges[0].First && number <= Ranges[^1].Last;

    private static (int First, int Last, int Status, string Title) Range(int number) =>
        Ranges.FirstOrDefault(r => number >= r.First && number <= r.Last) is { Status: > 0 } range ? range : Ranges[0];
}
