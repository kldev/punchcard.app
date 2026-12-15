using Punchcard.Api.Common.Endpoints;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Assignments;

/// <summary>Assignments: every endpoint needs a session.</summary>
public sealed class AssignmentsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Assignments").RequireSignedIn();

        ListAssignments.Map(group);
        GetAssignment.Map(group);
        MyAssignments.Map(group);
        CreateAssignment.Map(group);
        ChangeAssignmentDates.Map(group);
        DeleteAssignment.Map(group);
    }
}
