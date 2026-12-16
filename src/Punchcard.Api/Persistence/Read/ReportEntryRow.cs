using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of app.report_entries(@from, @to): one hours entry with what the reports group and filter by.</summary>
public sealed class ReportEntryRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("employee_id")]
    public long EmployeeId { get; init; }

    [Column("employee_name")]
    public required string EmployeeName { get; init; }

    /// <summary>The current supervisor of the person.</summary>
    [Column("supervisor_id")]
    public long? SupervisorId { get; init; }

    [Column("account_id")]
    public long? AccountId { get; init; }

    [Column("project_code")]
    public required string ProjectCode { get; init; }

    [Column("project_name")]
    public required string ProjectName { get; init; }

    [Column("day")]
    public DateOnly Day { get; init; }

    /// <summary>The Monday of the week of the day.</summary>
    [Column("week")]
    public DateOnly Week { get; init; }

    [Column("minutes")]
    public int Minutes { get; init; }

    /// <summary>The month of the entry is approved.</summary>
    [Column("approved")]
    public bool Approved { get; init; }
}
