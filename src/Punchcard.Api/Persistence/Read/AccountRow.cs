using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of the view account_list.</summary>
public sealed class AccountRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("username")]
    public required string Username { get; init; }

    [Column("status")]
    public required string Status { get; init; }

    [Column("must_change_password")]
    public bool MustChangePassword { get; init; }

    [Column("failed_attempts")]
    public short FailedAttempts { get; init; }

    [Column("locked_until")]
    public DateTime? LockedUntil { get; init; }

    [Column("last_sign_in_at")]
    public DateTime? LastSignInAt { get; init; }

    [Column("changed_at")]
    public DateTime? ChangedAt { get; init; }

    [Column("employee_id")]
    public long? EmployeeId { get; init; }

    /// <summary>The role codes joined by a comma, employee first; null when the account has none.</summary>
    [Column("roles")]
    public string? Roles { get; init; }
}
