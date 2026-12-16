using Punchcard.Api.Common.Endpoints;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Employees;

/// <summary>Employees: every endpoint needs a session.</summary>
public sealed class EmployeesEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Employees").RequireSignedIn();

        ListEmployees.Map(group);
        SuggestEmployees.Map(group);
        GetEmployee.Map(group);
        CreateEmployee.Map(group);
        RenameEmployee.Map(group);
        ChangeEmployment.Map(group);
        ChangeSupervisor.Map(group);
    }
}
