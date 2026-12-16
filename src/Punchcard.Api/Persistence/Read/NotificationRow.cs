using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of the view notification_list: what a person is told, with when they read it.</summary>
public sealed class NotificationRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("account_id")]
    public long AccountId { get; init; }

    /// <summary>month or assignment.</summary>
    [Column("kind")]
    public required string Kind { get; init; }

    [Column("title")]
    public required string Title { get; init; }

    [Column("detail")]
    public string? Detail { get; init; }

    /// <summary>The path of the page it is about, such as /approvals.</summary>
    [Column("link")]
    public required string Link { get; init; }

    [Column("created_at")]
    public DateTime CreatedAt { get; init; }

    /// <summary>null: not read yet.</summary>
    [Column("read_at")]
    public DateTime? ReadAt { get; init; }
}
