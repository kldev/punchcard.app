using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of the view month_list: the approval of one person's hours of one month.</summary>
public sealed class MonthRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("employee_id")]
    public long EmployeeId { get; init; }

    [Column("account_id")]
    public long? AccountId { get; init; }

    /// <summary>The first day of the month.</summary>
    [Column("month")]
    public DateOnly Month { get; init; }

    [Column("status")]
    public required string Status { get; init; }

    [Column("row_version")]
    public required byte[] RowVersion { get; init; }

    [Column("status_changed_at")]
    public DateTime StatusChangedAt { get; init; }
}
