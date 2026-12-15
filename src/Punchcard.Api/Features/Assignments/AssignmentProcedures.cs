using System.Data;
using Dapper;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Features.Assignments;

/// <summary>app.assignment_create: an employee on a project from one day to another (null: open); its id.</summary>
public sealed record AssignmentCreate(long EmployeeId, string ProjectCode, DateOnly From, DateOnly? To = null)
    : IProcedure<long>
{
    public string Name => "app.assignment_create";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("employee_id", EmployeeId)
            .Code("project_code", ProjectCode, ProjectColumns.Code)
            .Date("starts_on", From)
            .Date("ends_on", To)
            .Output("new_assignment_id", DbType.Int64);

    public long Result(DynamicParameters output) => output.Get<long>("new_assignment_id");
}

/// <summary>app.assignment_dates_change: true when the dates changed.</summary>
public sealed record AssignmentDatesChange(long AssignmentId, DateOnly From, DateOnly? To) : IProcedure<bool>
{
    public string Name => "app.assignment_dates_change";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("assignment_id", AssignmentId)
            .Date("starts_on", From)
            .Date("ends_on", To)
            .Output("changed", DbType.Boolean);

    public bool Result(DynamicParameters output) => output.Get<bool>("changed");
}

/// <summary>app.assignment_delete: removes an assignment made by mistake.</summary>
public sealed record AssignmentDelete(long AssignmentId) : IProcedure<bool>
{
    public string Name => "app.assignment_delete";

    public DynamicParameters Parameters() => new DynamicParameters().Id("assignment_id", AssignmentId);

    public bool Result(DynamicParameters output) => true;
}
