using Punchcard.Api.Common.Endpoints;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Accounts;

/// <summary>Accounts: every endpoint needs a session.</summary>
public sealed class AccountsEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Accounts").RequireSignedIn();

        ListAccounts.Map(group);
        CreateAccount.Map(group);
        AddAccountRole.Map(group);
        RemoveAccountRole.Map(group);
        ListSignIns.Map(group);
        ChangeAccountStatus.Map(group);
        ResetPassword.Map(group);
    }
}
