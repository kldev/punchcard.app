using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of the view audit_sign_in_list: one sign-in attempt, also with an unknown username (no account).</summary>
public sealed class AuditSignInRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("attempted_at")]
    public DateTime AttemptedAt { get; init; }

    [Column("result")]
    public required string Result { get; init; }

    [Column("account_id")]
    public long? AccountId { get; init; }

    [Column("username")]
    public string? Username { get; init; }

    [Column("employee_name")]
    public string? EmployeeName { get; init; }

    [Column("locked_until")]
    public DateTime? LockedUntil { get; init; }

    [Column("ip_address")]
    public string? IpAddress { get; init; }

    [Column("user_agent")]
    public string? UserAgent { get; init; }
}
