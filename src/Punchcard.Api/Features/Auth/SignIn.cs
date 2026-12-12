using System.ComponentModel.DataAnnotations;
using System.Text;
using Mediator;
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

    public sealed record Command(string Username, string Password) : ICommand<SignedIn?>
    {
        // The password never reaches a log, not even through ToString.
        private bool PrintMembers(StringBuilder builder)
        {
            builder.Append("Username = ").Append(Username);
            return true;
        }
    }

    /// <summary>A started session: the account and the key for the cookie (never in the answer's body).</summary>
    public sealed record SignedIn(long AccountId, string Username, string Key);

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Auth.SignIn, Endpoint)
            .WithName(nameof(SignIn))
            .WithSummary("Sign in and start a session");

    private static async Task<Results<Ok<Response>, ProblemHttpResult>> Endpoint(
        Request request,
        ISender sender,
        IOptions<SessionLifetimeOptions> options,
        HttpResponse response,
        CancellationToken ct
    )
    {
        if (await sender.Send(new Command(request.Username, request.Password), ct) is not { } signedIn)
            return SessionCookie.Unauthorized("The username or password is wrong.");

        SessionCookie.Set(response, signedIn.Key, options.Value.MaxAge);
        return TypedResults.Ok(new Response(signedIn.AccountId, signedIn.Username));
    }

    /// <summary>
    /// Null for every way of failing, so the answer does not tell which one it was: also a locked account (wrong
    /// passwords, <see cref="SignInLockOptions"/>), even with the right password. Only a wrong password of an account that
    /// may sign in now is counted.
    /// </summary>
    internal sealed class Handler(ISessionStore sessions, ILogger<Handler> logger) : ICommandHandler<Command, SignedIn?>
    {
        /// <summary>Checked when the username does not exist, so that answer takes as long as a wrong password.</summary>
        private static readonly Lazy<string> NobodysHash = new(() => Passwords.Hash(Guid.NewGuid().ToString()));

        public async ValueTask<SignedIn?> Handle(Command command, CancellationToken ct)
        {
            var account = await sessions.FindAccountAsync(command.Username, ct);
            var passwordMatches = Passwords.Verify(command.Password, account?.PasswordHash ?? NobodysHash.Value);

            if (account?.PasswordHash is null || !account.CanSignIn(DateTime.UtcNow))
                return null;

            if (!passwordMatches)
            {
                if (await sessions.FailedAsync(account.Id, ct) is { } lockedUntil)
                    logger.LogWarning(
                        "Signing in to account {AccountId} is locked until {LockedUntil} after wrong passwords",
                        account.Id,
                        lockedUntil
                    );
                return null;
            }

            return new SignedIn(account.Id, command.Username, await sessions.StartAsync(account.Id, ct));
        }
    }
}
