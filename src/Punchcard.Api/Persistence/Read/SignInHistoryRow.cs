using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of the view sign_in_history: one sign-in attempt of an account.</summary>
public sealed class SignInHistoryRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("account_id")]
    public long AccountId { get; init; }

    [Column("attempted_at")]
    public DateTime AttemptedAt { get; init; }

    [Column("result")]
    public required string Result { get; init; }

    [Column("session_id")]
    public long? SessionId { get; init; }

    [Column("locked_until")]
    public DateTime? LockedUntil { get; init; }

    [Column("ip_address")]
    public string? IpAddress { get; init; }

    [Column("user_agent")]
    public string? UserAgent { get; init; }
}
