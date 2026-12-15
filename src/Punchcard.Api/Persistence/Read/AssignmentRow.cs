using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of the view assignment_list: an assignment with its employee, their account and the project.</summary>
public sealed class AssignmentRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("employee_id")]
    public long EmployeeId { get; init; }

    [Column("employee_name")]
    public required string EmployeeName { get; init; }

    /// <summary>The employee's account; null for an employee without one.</summary>
    [Column("account_id")]
    public long? AccountId { get; init; }

    [Column("project_code")]
    public required string ProjectCode { get; init; }

    [Column("project_name")]
    public required string ProjectName { get; init; }

    [Column("project_status")]
    public required string ProjectStatus { get; init; }

    [Column("starts_on")]
    public DateOnly From { get; init; }

    [Column("ends_on")]
    public DateOnly? To { get; init; }

    [Column("changed_at")]
    public DateTime ChangedAt { get; init; }
}
