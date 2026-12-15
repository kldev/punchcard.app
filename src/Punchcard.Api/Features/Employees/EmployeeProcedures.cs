using System.Data;
using Dapper;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Features.Employees;

/// <summary>app.employee_create: a new employee without an account; the result is its id.</summary>
public sealed record EmployeeCreate(
    string EmployeeName,
    DateOnly EmployedFrom,
    DateOnly? EmployedTo = null,
    long? SupervisorId = null
) : IProcedure<long>
{
    public string Name => "app.employee_create";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Text("name", EmployeeName, EmployeeColumns.Name)
            .Date("employed_from", EmployedFrom)
            .Date("employed_to", EmployedTo)
            .Id("supervisor_id", SupervisorId)
            .Output("new_employee_id", DbType.Int64);

    public long Result(DynamicParameters output) => output.Get<long>("new_employee_id");
}

/// <summary>app.employee_rename: true when the name changed (the same name again changes nothing).</summary>
public sealed record EmployeeRename(long EmployeeId, string EmployeeName) : IProcedure<bool>
{
    public string Name => "app.employee_rename";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("employee_id", EmployeeId)
            .Text("name", EmployeeName, EmployeeColumns.Name)
            .Output("changed", DbType.Boolean);

    public bool Result(DynamicParameters output) => output.Get<bool>("changed");
}

/// <summary>app.employee_employment_change: true when the dates changed.</summary>
public sealed record EmployeeEmploymentChange(long EmployeeId, DateOnly EmployedFrom, DateOnly? EmployedTo)
    : IProcedure<bool>
{
    public string Name => "app.employee_employment_change";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("employee_id", EmployeeId)
            .Date("employed_from", EmployedFrom)
            .Date("employed_to", EmployedTo)
            .Output("changed", DbType.Boolean);

    public bool Result(DynamicParameters output) => output.Get<bool>("changed");
}

/// <summary>app.employee_supervisor_change: true when the supervisor changed; null puts the person at the top.</summary>
public sealed record EmployeeSupervisorChange(long EmployeeId, long? SupervisorId) : IProcedure<bool>
{
    public string Name => "app.employee_supervisor_change";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("employee_id", EmployeeId)
            .Id("supervisor_id", SupervisorId)
            .Output("changed", DbType.Boolean);

    public bool Result(DynamicParameters output) => output.Get<bool>("changed");
}
