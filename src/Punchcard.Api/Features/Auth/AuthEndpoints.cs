using Punchcard.Api.Common.Endpoints;

namespace Punchcard.Api.Features.Auth;

/// <summary>Sign-in and the session: open to everybody, so each endpoint says whether it needs a session.</summary>
public sealed class AuthEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("").WithTags("Auth");

        SignIn.Map(group);
        SignOut.Map(group);
        Me.Map(group);
        ChangePassword.Map(group);
        ActAs.Map(group);
        EndActAs.Map(group);
        ListMySessions.Map(group);
        EndMySession.Map(group);
        ListMySignIns.Map(group);
    }
}
