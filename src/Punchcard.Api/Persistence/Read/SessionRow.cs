using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of the view session_list: one session with the address and browser of the sign-in that started it.</summary>
public sealed class SessionRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("account_id")]
    public long AccountId { get; init; }

    [Column("started_at")]
    public DateTime StartedAt { get; init; }

    [Column("last_used_at")]
    public DateTime LastUsedAt { get; init; }

    [Column("ended_at")]
    public DateTime? EndedAt { get; init; }

    [Column("acting_as_account_id")]
    public long? ActingAsAccountId { get; init; }

    [Column("ip_address")]
    public string? IpAddress { get; init; }

    [Column("user_agent")]
    public string? UserAgent { get; init; }
}
