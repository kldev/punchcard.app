using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of the view employee_list: an employee with the name of the supervisor and the account, if any.</summary>
public sealed class EmployeeRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("name")]
    public required string Name { get; init; }

    [Column("supervisor_id")]
    public long? SupervisorId { get; init; }

    [Column("supervisor_name")]
    public string? SupervisorName { get; init; }

    [Column("employed_from")]
    public DateOnly EmployedFrom { get; init; }

    [Column("employed_to")]
    public DateOnly? EmployedTo { get; init; }

    /// <summary>Works here today: no last day, or it is today or later (today in Poland, app.company_today).</summary>
    [Column("employed")]
    public bool Employed { get; init; }

    [Column("account_id")]
    public long? AccountId { get; init; }

    [Column("username")]
    public string? Username { get; init; }

    [Column("changed_at")]
    public DateTime ChangedAt { get; init; }
}
