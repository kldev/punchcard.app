using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of the view month_comment_list: a comment on a month, with its author.</summary>
public sealed class MonthCommentRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("month_id")]
    public long MonthId { get; init; }

    [Column("employee_id")]
    public long EmployeeId { get; init; }

    [Column("month")]
    public DateOnly Month { get; init; }

    [Column("author_account_id")]
    public long AuthorAccountId { get; init; }

    [Column("author_name")]
    public required string AuthorName { get; init; }

    /// <summary>The action it came with (<see cref="Common.MonthAction"/>); null for a comment without one.</summary>
    [Column("action")]
    public string? Action { get; init; }

    [Column("content")]
    public required string Content { get; init; }

    [Column("created_at")]
    public DateTime CreatedAt { get; init; }
}
