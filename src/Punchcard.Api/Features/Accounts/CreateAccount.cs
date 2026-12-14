using System.ComponentModel.DataAnnotations;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;
using Punchcard.Api.Telemetry;

namespace Punchcard.Api.Features.Accounts;

/// <summary>
/// POST /api/accounts: a new active account with a password (hashed here, bcrypt) for an employee who has none
/// (docs/domain.md, Account; the employee comes first, POST /api/employees). Only an owner creates accounts
/// (docs/domain.md, Roles); anyone else gets 403 with 51300. A password breaking <see cref="PasswordRules"/> is a 400
/// with 51051 or 51052; an employee that does not exist is a 404 (51405); an employee with an account already (51910)
/// and a taken username (51901) are a 409 from the procedure.
/// </summary>
public static class CreateAccount
{
    public sealed record Request(
        [property: Required] long EmployeeId,
        [property: Required, MaxLength(AccountColumns.Username)] string Username,
        [property: Required] string Password
    );

    public sealed record Response(long Id, long EmployeeId, string Username);

    public sealed record Command(long EmployeeId, string Username, string Password) : ICommand<Response>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Accounts.Create, Endpoint)
            .RequireRole(AccountRole.Owner)
            .WithName(nameof(CreateAccount))
            .WithSummary("Create an account for an employee");

    private static async Task<Created<Response>> Endpoint(Request request, ISender sender, CancellationToken ct) =>
        TypedResults.Created(
            (string?)null,
            await sender.Send(new Command(request.EmployeeId, request.Username, request.Password), ct)
        );

    /// <summary>Runs in the transaction of TransactionBehavior.</summary>
    internal sealed class Handler(DbSession db, PunchcardMetrics metrics) : ICommandHandler<Command, Response>
    {
        public async ValueTask<Response> Handle(Command command, CancellationToken ct)
        {
            PasswordRules.Ensure(command.Username, command.Password);
            var id = await db.CallAsync(
                AccountsCreate.WithPassword(command.EmployeeId, command.Username, command.Password),
                ct
            );
            metrics.AccountCreated();
            return new Response(id, command.EmployeeId, command.Username);
        }
    }
}
