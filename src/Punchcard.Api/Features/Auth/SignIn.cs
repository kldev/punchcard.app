using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;
using Punchcard.Api.Common;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Auth;

/// <summary>
/// POST /api/auth/sign-in: checks the password in .NET (bcrypt) and starts a session; the browser gets its key in an
/// HttpOnly cookie. A wrong username, a wrong password and an inactive account get the same 401.
/// </summary>
public static class SignIn
{
    public sealed record Request(
        [property: Required, MaxLength(AccountColumns.Username)] string Username,
        [property: Required, MaxLength(PasswordRules.MaxLength)] string Password
    );

    public sealed record Response(long Id, string Username);

    /// <summary>Checked when the username does not exist, so that answer takes as long as a wrong password.</summary>
    private static readonly Lazy<string> NobodysHash = new(() => Passwords.Hash(Guid.NewGuid().ToString()));

    private static async Task<Results<Ok<Response>, ProblemHttpResult>> Handle(
        Request request,
        ISessionStore sessions,
        IOptions<SessionLifetimeOptions> options,
        HttpResponse response,
        CancellationToken ct
    )
    {
        var account = await sessions.FindAccountAsync(request.Username, ct);
        var passwordMatches = Passwords.Verify(request.Password, account?.PasswordHash ?? NobodysHash.Value);

        if (account is null || account.PasswordHash is null || !passwordMatches || !account.CanSignIn(DateTime.UtcNow))
            return SessionCookie.Unauthorized("The username or password is wrong.");

        var key = await sessions.StartAsync(account.Id, ct);
        SessionCookie.Set(response, key, options.Value.MaxAge);
        return TypedResults.Ok(new Response(account.Id, request.Username));
    }

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Auth.SignIn, Handle)
            .WithName(nameof(SignIn))
            .WithSummary("Sign in and start a session");
}
