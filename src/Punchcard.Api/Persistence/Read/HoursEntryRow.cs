using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of the view hours_entry_list: one cell, the hours of a person on a project on a day.</summary>
public sealed class HoursEntryRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("employee_id")]
    public long EmployeeId { get; init; }

    [Column("account_id")]
    public long? AccountId { get; init; }

    [Column("project_code")]
    public required string ProjectCode { get; init; }

    [Column("day")]
    public DateOnly Day { get; init; }

    [Column("minutes")]
    public int Minutes { get; init; }

    [Column("note")]
    public string? Note { get; init; }

    [Column("row_version")]
    public required byte[] RowVersion { get; init; }

    [Column("changed_at")]
    public DateTime ChangedAt { get; init; }
}
