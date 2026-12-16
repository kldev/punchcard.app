using Punchcard.Api.Common;
using Punchcard.Api.Common.Endpoints;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Audit;

/// <summary>The audit, read only: an owner (manage_accounts) reads every sign-in attempt and every change.</summary>
public sealed class AuditEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Audit").RequireSignedIn().RequireCapability(Capability.ManageAccounts);

        ListAuditSignIns.Map(group);
        ListAuditChanges.Map(group);
    }
}
