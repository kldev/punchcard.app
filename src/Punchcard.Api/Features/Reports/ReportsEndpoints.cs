using Punchcard.Api.Common.Endpoints;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Reports;

/// <summary>
/// Reports (docs/domain.md, Reports): every endpoint needs a session and a period; each answers as JSON or, with
/// format=csv, as a CSV file. Project reports only for those who see everyone's hours.
/// </summary>
public sealed class ReportsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Reports").RequireSignedIn();

        MyHours.Map(group);
        AllProjects.Map(group);
        ProjectHours.Map(group);
        ProjectsWithoutPeople.Map(group);
        WeekHours.Map(group);
    }
}
