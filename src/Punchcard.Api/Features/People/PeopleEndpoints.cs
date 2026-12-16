using Punchcard.Api.Common;
using Punchcard.Api.Common.Endpoints;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.People;

/// <summary>People and accounts together, for the People screen: an owner (manage_accounts) only.</summary>
public sealed class PeopleEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("People").RequireSignedIn().RequireCapability(Capability.ManageAccounts);

        ListPeople.Map(group);
        PeopleSummary.Map(group);
    }
}
