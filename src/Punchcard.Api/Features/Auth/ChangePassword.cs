using System.ComponentModel.DataAnnotations;
using System.Text;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Persistence;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Auth;

/// <summary>
/// PUT /api/auth/password: the signed-in person changes their own password with the current one (docs/domain.md,
/// Account). Also a temporary password from an owner, which this clears. The other sessions of the account end; this one
/// stays. Refused while an owner acts as the account (403, 51308): the password stays the person's. Refused, all at
/// once: a wrong current password (400, 51053), a new one breaking <see cref="PasswordRules"/>
/// (400, 51051, 51057, 51052); 401 without a session.
/// </summary>
public static class ChangePassword
{
    public sealed record Request(
        [property: Required, MaxLength(PasswordRules.MaxLength)] string CurrentPassword,
        [property: Required, MaxLength(PasswordRules.MaxLength)] string NewPassword
    );

    public sealed record Command(string CurrentPassword, string NewPassword) : ICommand<bool>
    {
        // Passwords never reach a log, not even through ToString.
        private bool PrintMembers(StringBuilder builder) => false;
    }

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Auth.Password, Endpoint)
            .RequireSignedIn()
            .AllowedBeforePasswordChange()
            .WithName(nameof(ChangePassword))
            .WithSummary("Change one's own password");

    private static async Task<NoContent> Endpoint(Request request, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(request.CurrentPassword, request.NewPassword), ct);
        return TypedResults.NoContent();
    }

    /// <summary>Runs in the transaction of TransactionBehavior.</summary>
    internal sealed class Handler(
        DbSession db,
        ReadDbContext read,
        ISessionStore sessions,
        ICurrentPerson person,
        IOptions<PasswordOptions> passwords
    ) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct)
        {
            if (person.ActedBy is not null)
                throw new RefusedException([
                    new Problem(51308, null, "Acting as somebody, nobody changes their password."),
                ]);

            var username = await read.Accounts.WithId(person.UserId).Select(a => a.Username).SingleOrDefaultAsync(ct)
                ?? throw new RefusedException([new Problem(51405, null, "The account does not exist.")]);
            var hash = (await sessions.FindAccountAsync(username, ct))?.PasswordHash;

            List<Problem> problems = [];
            if (hash is null || !Passwords.Verify(command.CurrentPassword, hash))
                problems.Add(new Problem(51053, "#/currentPassword", "The current password is wrong."));
            problems.AddRange(
                PasswordRules
                    .Check(username, command.NewPassword, passwords.Value)
                    .Select(p => p with { Pointer = "#/newPassword" })
            );
            if (problems.Count > 0)
                throw new RefusedException(problems);

            return await db.CallAsync(AccountPasswordChange.WithPassword(person.SessionId, command.NewPassword), ct);
        }
    }
}
