using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Auth;

/// <summary>POST /api/auth/sign-out: ends the session of the cookie and removes the cookie. Without a session, too.</summary>
public static class SignOut
{
    public static async Task<NoContent> Handle(
        HttpRequest request,
        HttpResponse response,
        ISessionStore sessions,
        CancellationToken ct
    )
    {
        if (request.Cookies[SessionCookie.Name] is { Length: > 0 } key)
            await sessions.EndAsync(key, ct);

        SessionCookie.Delete(response);
        return TypedResults.NoContent();
    }

    public static IEndpointRouteBuilder MapSignOut(this IEndpointRouteBuilder app)
    {
        app.MapPost(ApiEndpoints.SignOut, Handle).WithName(nameof(SignOut)).WithTags("Auth");
        return app;
    }
}
