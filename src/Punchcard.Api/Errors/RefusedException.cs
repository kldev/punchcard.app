namespace Punchcard.Api.Errors;

public sealed record Problem(int Number, string? Pointer, string Detail);

/// <summary>All problems of one request; the API turns it into ProblemDetails with the status of the range.</summary>
public sealed class RefusedException(IReadOnlyList<Problem> problems) : Exception(problems[0].Detail)
{
    public IReadOnlyList<Problem> Problems { get; } = problems;

    public int Status =>
        Problems[0].Number switch
        {
            >= 51300 and <= 51399 => 403,
            >= 51400 and <= 51499 => 404,
            >= 51900 and <= 51999 => 409,
            _ => 400,
        };
}
