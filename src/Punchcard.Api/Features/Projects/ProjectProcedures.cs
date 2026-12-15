using System.Data;
using Dapper;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Features.Projects;

/// <summary>app.project_create: a new planned project; the result is its id.</summary>
public sealed record ProjectCreate(
    string Code,
    string ProjectName,
    DateOnly StartsOn,
    DateOnly? EndsOn = null,
    int? PlannedMinutes = null
) : IProcedure<long>
{
    public string Name => "app.project_create";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Code("code", Code, ProjectColumns.Code)
            .Text("name", ProjectName, ProjectColumns.Name)
            .Date("starts_on", StartsOn)
            .Date("ends_on", EndsOn)
            .Int("planned_minutes", PlannedMinutes)
            .Output("new_project_id", DbType.Int64);

    public long Result(DynamicParameters output) => output.Get<long>("new_project_id");
}

/// <summary>app.project_rename: true when the name changed.</summary>
public sealed record ProjectRename(string Code, string ProjectName) : IProcedure<bool>
{
    public string Name => "app.project_rename";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Code("code", Code, ProjectColumns.Code)
            .Text("name", ProjectName, ProjectColumns.Name)
            .Output("changed", DbType.Boolean);

    public bool Result(DynamicParameters output) => output.Get<bool>("changed");
}

/// <summary>app.project_dates_change: true when the dates changed.</summary>
public sealed record ProjectDatesChange(string Code, DateOnly StartsOn, DateOnly? EndsOn) : IProcedure<bool>
{
    public string Name => "app.project_dates_change";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Code("code", Code, ProjectColumns.Code)
            .Date("starts_on", StartsOn)
            .Date("ends_on", EndsOn)
            .Output("changed", DbType.Boolean);

    public bool Result(DynamicParameters output) => output.Get<bool>("changed");
}

/// <summary>app.project_planned_hours_change: true when the planned minutes changed; null clears them.</summary>
public sealed record ProjectPlannedHoursChange(string Code, int? PlannedMinutes) : IProcedure<bool>
{
    public string Name => "app.project_planned_hours_change";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Code("code", Code, ProjectColumns.Code)
            .Int("planned_minutes", PlannedMinutes)
            .Output("changed", DbType.Boolean);

    public bool Result(DynamicParameters output) => output.Get<bool>("changed");
}

/// <summary>app.project_status_change: true when the status changed.</summary>
public sealed record ProjectStatusChange(string Code, string Status) : IProcedure<bool>
{
    public string Name => "app.project_status_change";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Code("code", Code, ProjectColumns.Code)
            .Code("status", Status, ProjectStatus.Length)
            .Output("changed", DbType.Boolean);

    public bool Result(DynamicParameters output) => output.Get<bool>("changed");
}
