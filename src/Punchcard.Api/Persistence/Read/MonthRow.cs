using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of the view month_list: the approval of one person's hours of one month.</summary>
public sealed class MonthRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("employee_id")]
    public long EmployeeId { get; init; }

    [Column("employee_name")]
    public required string EmployeeName { get; init; }

    /// <summary>The current supervisor of the person, who decides about the month; null: an owner decides.</summary>
    [Column("supervisor_id")]
    public long? SupervisorId { get; init; }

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

    /// <summary>The account of the last action: for an approved or returned month who decided or reopened it.</summary>
    [Column("status_changed_by")]
    public long? StatusChangedBy { get; init; }

    [Column("status_changed_by_name")]
    public string? StatusChangedByName { get; init; }

    /// <summary>The last return or reopening; hours entries changed after it are new to the supervisor.</summary>
    [Column("returned_at")]
    public DateTime? ReturnedAt { get; init; }

    /// <summary>All hours of the month, every project, as minutes.</summary>
    [Column("minutes")]
    public int Minutes { get; init; }

    /// <summary>Days above 12 hours of all projects, marked for the supervisor.</summary>
    [Column("long_days")]
    public int LongDays { get; init; }
}
