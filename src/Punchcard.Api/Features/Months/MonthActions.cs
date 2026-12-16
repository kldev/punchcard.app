using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Features.Months;

/// <summary>
/// What every action on a month takes and gives (docs/domain-library.md, Month action): the version the person saw and
/// an optional comment; the month's new status and version.
/// </summary>
public static class MonthActions
{
    /// <summary>The version from the last read of the month (none for a month without hours) and a comment.</summary>
    public sealed record Request(byte[]? RowVersion, string? Comment = null);

    public sealed record Response(DateOnly Month, string Status, byte[] RowVersion);

    /// <summary>
    /// The comment as the procedure gets it (trimmed, empty is none), after the checks the API makes first: 51044, 51042
    /// when the action needs a comment, and the problems the caller found before. All of them at once (400); the
    /// procedure checks them again.
    /// </summary>
    public static string? CheckedComment(string? comment, bool required, params IEnumerable<Problem> before)
    {
        var normalized = MonthComment.Normalize(comment);
        var problems = before.Concat(MonthComment.Check(normalized, required)).ToList();
        return problems.Count > 0 ? throw new RefusedException(problems) : normalized;
    }

    /// <summary>51302 before the procedure, which checks it again: nobody decides about their own month.</summary>
    public static async Task EnsureNotOwnAsync(ReadDbContext db, long accountId, long employeeId, CancellationToken ct)
    {
        if (await db.EmployeeOfAsync(accountId, ct) == employeeId)
            throw new RefusedException([new Problem(51302, null, "Nobody decides about their own month.")]);
    }
}
