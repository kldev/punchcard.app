using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of the view people_list: an employee with their account, if any, and whether they need attention.</summary>
public sealed class PersonRow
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

    [Column("employed")]
    public bool Employed { get; init; }

    [Column("account_id")]
    public long? AccountId { get; init; }

    [Column("username")]
    public string? Username { get; init; }

    /// <summary>active or blocked (also blocked once the employment ended); null without an account.</summary>
    [Column("account_status")]
    public string? AccountStatus { get; init; }

    [Column("must_change_password")]
    public bool? MustChangePassword { get; init; }

    [Column("failed_attempts")]
    public short? FailedAttempts { get; init; }

    [Column("locked_until")]
    public DateTime? LockedUntil { get; init; }

    [Column("last_sign_in_at")]
    public DateTime? LastSignInAt { get; init; }

    /// <summary>The roles joined by commas (employee, manager, owner); null without an account or roles.</summary>
    [Column("roles")]
    public string? Roles { get; init; }

    /// <summary>Works here today and cannot sign in as usual: no account, a temporary password, locked now.</summary>
    [Column("needs_attention")]
    public bool NeedsAttention { get; init; }
}
