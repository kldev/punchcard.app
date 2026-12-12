using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of app.seed_accounts().</summary>
public sealed class SeedAccountRow
{
    [Column("username")]
    public required string Username { get; init; }

    [Column("kind")]
    public required string Kind { get; init; }

    [Column("expected")]
    public int Expected { get; init; }

    [Column("existing")]
    public int Existing { get; init; }
}
