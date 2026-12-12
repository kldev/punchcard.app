using System.Data;
using System.Net.Http.Json;
using Dapper;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Tests.Infrastructure;

public static class SignedInClients
{
    private const string Password = "signed-in-client";

    /// <summary>
    /// A client over https (the session cookie is Secure) that keeps cookies, as a browser does. Without a session.
    /// </summary>
    public static HttpClient Client(this ApiFactory api) =>
        api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    /// <summary>A new account of its own, signed in: the client sends its session cookie with every request.</summary>
    public static async Task<HttpClient> SignedInClientAsync(this ApiFactory api, CancellationToken ct)
    {
        var username = $"signed.{Guid.NewGuid():N}"[..30];
        await using (var db = new SqlConnection(api.ConnectionString))
        {
            var systemId = await db.QuerySingleAsync<long>("SELECT id FROM app.accounts WHERE username = N'system'");
            await db.ExecuteAsync(
                new CommandDefinition(
                    "app.accounts_create",
                    new DynamicParameters()
                        .Id("user_id", systemId)
                        .Text("username", username, 100)
                        .Code("password_hash", Passwords.Hash(Password), 255)
                        .Output("new_user_id", DbType.Int64)
                        .Output("problems", DbType.String, -1),
                    commandType: CommandType.StoredProcedure,
                    cancellationToken: ct
                )
            );
        }

        var client = api.Client();
        var response = await client.PostAsJsonAsync(ApiEndpoints.SignIn, new SignIn.Request(username, Password), ct);
        response.EnsureSuccessStatusCode();
        return client;
    }
}
