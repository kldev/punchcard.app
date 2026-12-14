using Punchcard.Api.Common.Endpoints;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Employees;

/// <summary>Employees: every endpoint needs a session.</summary>
public sealed class EmployeesEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Employees").RequireSignedIn();

        CreateEmployee.Map(group);
    }
}
