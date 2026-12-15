using Punchcard.Api.Common.Endpoints;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Projects;

/// <summary>Projects: every endpoint needs a session.</summary>
public sealed class ProjectsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Projects").RequireSignedIn();

        ListProjects.Map(group);
        GetProject.Map(group);
        CreateProject.Map(group);
        RenameProject.Map(group);
        ChangeProjectDates.Map(group);
        ChangePlannedHours.Map(group);
        ChangeProjectStatus.Map(group);
    }
}
