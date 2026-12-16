using Punchcard.Api.Errors;

namespace Punchcard.Api.Common;

/// <summary>The codes of app.months.status (check ck_months_status; docs/domain-library.md, Month status).</summary>
public static class MonthStatus
{
    public const string Draft = "draft";
    public const string Submitted = "submitted";
    public const string Approved = "approved";
    public const string Returned = "returned";
    public static readonly string[] All = [Draft, Submitted, Approved, Returned];
}

/// <summary>
/// The codes of app.month_comments.action (check ck_month_comments_action; docs/domain-library.md, Month action): the
/// actions on a month, each moving it from one status to another.
/// </summary>
public static class MonthAction
{
    public const string Send = "send";
    public const string TakeBack = "take_back";
    public const string Approve = "approve";
    public const string Return = "return";
    public const string Reopen = "reopen";
    public static readonly string[] All = [Send, TakeBack, Approve, Return, Reopen];
}

/// <summary>
/// The comment that comes with an action on a month (docs/domain-library.md, Months and comments): 1 to 2 000 characters
/// (51044), trimmed; empty is no comment, which returning and reopening do not allow (51042). The procedures check both
/// again.
/// </summary>
public static class MonthComment
{
    public const int MaxLength = 2000;

    /// <summary>The comment as it is kept: trimmed, null when empty.</summary>
    public static string? Normalize(string? comment) => string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();

    /// <summary>The problem of a normalized comment that comes alone, without an action: it has 1 to 2000 characters.</summary>
    public static Problem? CheckAlone(string? comment) =>
        comment is null || comment.Length > MaxLength
            ? new Problem(51044, "#/comment", "A comment has 1 to 2000 characters.")
            : null;

    /// <summary>The problems of a normalized comment: too long, or missing where the action needs one.</summary>
    public static IEnumerable<Problem> Check(string? comment, bool required)
    {
        if (comment is null && required)
            yield return new Problem(51042, "#/comment", "Returning and reopening a month require a comment.");
        if (comment?.Length > MaxLength)
            yield return new Problem(51044, "#/comment", "A comment has 1 to 2000 characters.");
    }
}
