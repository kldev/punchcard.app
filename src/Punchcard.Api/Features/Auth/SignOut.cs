using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Auth;

/// <summary>POST /api/auth/sign-out: ends the session of the cookie and removes the cookie. Without a session, too.</summary>
public static class SignOut
{
    private static async Task<NoContent> Handle(
        HttpRequest request,
        HttpResponse response,
        ISessionStore sessions,
        CancellationToken ct
    )
    {
        if (SessionCookie.Read(request) is { } key)
            await sessions.EndAsync(key, ct);

        SessionCookie.Delete(response);
        return TypedResults.NoContent();
    }

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Auth.SignOut, Handle)
            .WithName(nameof(SignOut))
            .WithSummary("Sign out and end the session");
}
