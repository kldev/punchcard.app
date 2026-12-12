using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Accounts;

/// <summary>
/// POST /api/accounts: a new active account with a password (hashed here, bcrypt). Needs a session; every signed-in
/// person may create accounts (no roles yet). A password breaking <see cref="PasswordRules"/> is a 400 with 51051 or
/// 51052; a taken username is a 409 from the procedure.
/// </summary>
public static class CreateAccount
{
    public sealed record Request(
        [property: Required, MaxLength(AccountColumns.Username)] string Username,
        [property: Required] string Password
    );

    public sealed record Response(long Id, string Username);

    public static async Task<Created<Response>> Handle(Request request, DbSession db, CancellationToken ct)
    {
        PasswordRules.Ensure(request.Username, request.Password);
        var id = await db.CallAsync(AccountsCreate.WithPassword(request.Username, request.Password), ct);
        return TypedResults.Created((string?)null, new Response(id, request.Username));
    }

    public static IEndpointRouteBuilder MapCreateAccount(this IEndpointRouteBuilder app)
    {
        app.MapPost(ApiEndpoints.Accounts, Handle)
            .RequireSignedIn()
            .WithTransaction()
            .WithName(nameof(CreateAccount))
            .WithTags("Accounts");
        return app;
    }
}
