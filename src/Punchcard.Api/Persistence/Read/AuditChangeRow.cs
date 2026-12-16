using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of the view audit_change_list: one change of an audited table, without the rows themselves.</summary>
public sealed class AuditChangeRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("changed_at")]
    public DateTime ChangedAt { get; init; }

    /// <summary>With its schema, such as app.projects.</summary>
    [Column("table_name")]
    public required string TableName { get; init; }

    [Column("row_id")]
    public long RowId { get; init; }

    /// <summary>insert, update or delete.</summary>
    [Column("action")]
    public required string Action { get; init; }

    [Column("changed_by")]
    public long? ChangedBy { get; init; }

    [Column("changed_by_username")]
    public string? ChangedByUsername { get; init; }

    [Column("changed_by_name")]
    public string? ChangedByName { get; init; }

    [Column("acted_by")]
    public long? ActedBy { get; init; }

    [Column("acted_by_username")]
    public string? ActedByUsername { get; init; }

    [Column("acted_by_name")]
    public string? ActedByName { get; init; }

    /// <summary>The columns an update changed, joined by ", "; null for an insert and a delete.</summary>
    [Column("changed_fields")]
    public string? ChangedFields { get; init; }
}
