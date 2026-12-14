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
