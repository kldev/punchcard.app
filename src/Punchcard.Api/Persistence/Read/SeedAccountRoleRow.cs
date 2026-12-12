using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of app.seed_account_roles(): a role the seed gives, and whether the account has it.</summary>
public sealed class SeedAccountRoleRow
{
    [Column("username")]
    public required string Username { get; init; }

    [Column("role")]
    public required string Role { get; init; }

    [Column("account_id")]
    public long? AccountId { get; init; }

    [Column("has_role")]
    public bool HasRole { get; init; }
}
