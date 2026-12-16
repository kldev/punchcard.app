using System.ComponentModel.DataAnnotations;
using System.Text;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Persistence;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Accounts;

/// <summary>
/// PUT /api/accounts/{id}/password: an owner gives an account a temporary password (docs/domain.md, Account: there is no
/// email). The person must change it after signing in; until then only who-am-I, the change and signing out answer
/// (51306). Open sessions end and a lock after wrong passwords is lifted. Refused: a password breaking
/// <see cref="PasswordRules"/> (400, 51051, 51057, 51052), one's own account (403, 51305: change it instead), an account
/// that does not exist (404, 51405); anyone but an owner gets 403 (51300).
/// </summary>
public static class ResetPassword
{
    public sealed record Request([property: Required, MaxLength(PasswordRules.MaxLength)] string Password);

    public sealed record Command(long AccountId, string Password) : ICommand<bool>
    {
        // The password never reaches a log, not even through ToString.
        private bool PrintMembers(StringBuilder builder)
        {
            builder.Append("AccountId = ").Append(AccountId);
            return true;
        }
    }

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPut(ApiEndpoints.Accounts.Password, Endpoint)
            .RequireCapability(Capability.ManageAccounts)
            .WithName(nameof(ResetPassword))
            .WithSummary("Give an account a temporary password");

    private static async Task<NoContent> Endpoint(long id, Request request, ISender sender, CancellationToken ct)
    {
        await sender.Send(new Command(id, request.Password), ct);
        return TypedResults.NoContent();
    }

    /// <summary>Runs in the transaction of TransactionBehavior.</summary>
    internal sealed class Handler(DbSession db, ReadDbContext read, IOptions<PasswordOptions> passwords)
        : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct)
        {
            // The username is needed for the rule that a password is not the username.
            var username = await read
                .Accounts.WithId(command.AccountId)
                .Where(a => a.Username != SystemAccount.Username)
                .Select(a => a.Username)
                .SingleOrDefaultAsync(ct)
                ?? throw new RefusedException([new Problem(51405, null, "The account does not exist.")]);

            if (PasswordRules.Check(username, command.Password, passwords.Value) is { Count: > 0 } problems)
                throw new RefusedException(problems);

            return await db.CallAsync(AccountPasswordReset.WithPassword(command.AccountId, command.Password), ct);
        }
    }
}
