using System.ComponentModel.DataAnnotations.Schema;

namespace Punchcard.Api.Persistence.Read;

/// <summary>A row of the view project_list.</summary>
public sealed class ProjectRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("code")]
    public required string Code { get; init; }

    [Column("name")]
    public required string Name { get; init; }

    [Column("status")]
    public required string Status { get; init; }

    [Column("starts_on")]
    public DateOnly StartsOn { get; init; }

    [Column("ends_on")]
    public DateOnly? EndsOn { get; init; }

    /// <summary>Planned hours as whole minutes; null when not set.</summary>
    [Column("planned_minutes")]
    public int? PlannedMinutes { get; init; }

    [Column("changed_at")]
    public DateTime ChangedAt { get; init; }

    /// <summary>All hours of the project, of everybody, in minutes.</summary>
    [Column("minutes")]
    public int Minutes { get; init; }

    /// <summary>How many assignments cover today.</summary>
    [Column("people_now")]
    public int PeopleNow { get; init; }
}
