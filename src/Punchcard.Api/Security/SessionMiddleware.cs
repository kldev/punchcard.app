using Microsoft.AspNetCore.Http.HttpResults;

namespace Punchcard.Api.Security;

/// <summary>
/// Runs before the endpoints: reads the session key from the cookie, checks it in the database once and fills
/// <see cref="CurrentPerson"/>. Without a valid session the person stays empty; endpoints that need one refuse with 401
/// (<see cref="SignedInFilter"/>).
/// </summary>
internal sealed class SessionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ISessionStore sessions, CurrentPerson person)
    {
        if (
            SessionCookie.Read(context.Request) is { } key
            && await sessions.CheckAsync(key, context.RequestAborted) is { } session
        )
        {
            person.SignedIn(
                session.AccountId,
                session.Roles,
                session.SessionId,
                session.MustChangePassword,
                session.ActedBy
            );
        }

        await next(context);
    }
}

/// <summary>The cookie with the session key: HttpOnly (no JavaScript reads it), Secure, SameSite=Lax.</summary>
public static class SessionCookie
{
    public const string Name = "punchcard.session";

    /// <summary>The key of the request's cookie, or null without one.</summary>
    public static string? Read(HttpRequest request) => request.Cookies[Name] is { Length: > 0 } key ? key : null;

    /// <summary>401 as ProblemDetails: no valid session, or a sign-in that did not succeed.</summary>
    public static ProblemHttpResult Unauthorized(string title) =>
        TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: title);

    public static void Set(HttpResponse response, string key, TimeSpan maxAge) =>
        response.Cookies.Append(Name, key, Options(maxAge));

    public static void Delete(HttpResponse response) => response.Cookies.Delete(Name, Options(null));

    private static CookieOptions Options(TimeSpan? maxAge) =>
        new()
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = maxAge,
            IsEssential = true,
        };
}
