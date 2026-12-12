using System.Data;
using System.Net;
using System.Net.Http.Json;
using Dapper;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Security;

/// <summary>Sign-in, the session of every request, sign-out and the ways a session ends, on SQL Server.</summary>
[Collection(ApiCollection.Name)]
public sealed class SessionTest(ApiFactory api)
{
    private const string Password = "user512!";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // https: the cookie is Secure. No cookie container: the tests read Set-Cookie and send the key themselves.
    private HttpClient Client() =>
        api.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false }
        );

    private async Task<(long Id, string Username)> CreateAccountAsync()
    {
        var username = $"s{Guid.NewGuid():N}"[..20];
        await using var db = new SqlConnection(api.ConnectionString);
        var systemId = await db.QuerySingleAsync<long>("SELECT id FROM app.accounts WHERE username = N'system'");
        var parameters = new DynamicParameters()
            .Id("user_id", systemId)
            .Text("username", username, 100)
            .Code("password_hash", Passwords.Hash(Password), 255)
            .Output("new_user_id", DbType.Int64)
            .Output("problems", DbType.String, -1);
        await db.ExecuteAsync(
            new CommandDefinition(
                "app.accounts_create",
                parameters,
                commandType: CommandType.StoredProcedure,
                cancellationToken: Ct
            )
        );
        return (parameters.Get<long>("new_user_id"), username);
    }

    private async Task<(HttpResponseMessage Response, string? Key)> SignInAsync(string username, string password)
    {
        var response = await Client().PostAsJsonAsync(ApiEndpoints.SignIn, new SignIn.Request(username, password), Ct);
        var cookie = response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.FirstOrDefault(v => v.StartsWith($"{SessionCookie.Name}="))
            : null;
        return (response, cookie?.Split(';')[0][(SessionCookie.Name.Length + 1)..]);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? key)
    {
        var request = new HttpRequestMessage(method, path);
        if (key is not null)
            request.Headers.Add("Cookie", $"{SessionCookie.Name}={key}");
        return await Client().SendAsync(request, Ct);
    }

    private Task<HttpResponseMessage> MeAsync(string? key) => SendAsync(HttpMethod.Get, ApiEndpoints.Me, key);

    private async Task ExecuteAsync(string sql, object parameters)
    {
        await using var db = new SqlConnection(api.ConnectionString);
        await db.ExecuteAsync(sql, parameters);
    }

    [Fact]
    public async Task SignInGivesAnHttpOnlyCookieWhoseSessionIsThePersonOfTheNextRequest()
    {
        var (id, username) = await CreateAccountAsync();

        var (response, key) = await SignInAsync(username, Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookie = response.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith(SessionCookie.Name));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(43, key!.Length);

        var me = await MeAsync(key);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal(new Me.Response(id, username), await me.Content.ReadFromJsonAsync<Me.Response>(Ct));

        // The database holds the hash of the key, never the key.
        await using var db = new SqlConnection(api.ConnectionString);
        var hashes = (
            await db.QueryAsync<byte[]>("SELECT key_hash FROM app.sessions WHERE account_id = @id", new { id })
        ).ToList();
        Assert.Equal(SessionKeys.Hash(key), Assert.Single(hashes));
        Assert.NotNull(
            await db.QuerySingleAsync<DateTime?>("SELECT last_sign_in_at FROM app.accounts WHERE id = @id", new { id })
        );
    }

    [Theory]
    [InlineData(false, "wrong-password")]
    [InlineData(true, Password)]
    public async Task WrongPasswordAndUnknownUsernameGetTheSame401WithoutCookie(bool unknownUser, string password)
    {
        var (_, username) = await CreateAccountAsync();

        var (response, key) = await SignInAsync(unknownUser ? "nobody-" + username : username, password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(key);
        Assert.Contains("The username or password is wrong.", await response.Content.ReadAsStringAsync(Ct));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-session")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123456789")]
    public async Task WithoutAValidSessionMeIs401(string? key)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(key)).StatusCode);
    }

    [Fact]
    public async Task SignOutEndsTheSessionAndRemovesTheCookie()
    {
        var (id, username) = await CreateAccountAsync();
        var (_, key) = await SignInAsync(username, Password);

        var response = await SendAsync(HttpMethod.Post, ApiEndpoints.SignOut, key);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), v => v.StartsWith($"{SessionCookie.Name}=;"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(key)).StatusCode);
    }

    [Fact]
    public async Task DisabledAccountLosesItsSessionAtTheNextRequestAndCannotSignIn()
    {
        var (id, username) = await CreateAccountAsync();
        var (_, key) = await SignInAsync(username, Password);
        Assert.Equal(HttpStatusCode.OK, (await MeAsync(key)).StatusCode);

        await ExecuteAsync("UPDATE app.accounts SET status = 'disabled' WHERE id = @id", new { id });

        Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(key)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(username, Password)).Response.StatusCode);
    }

    [Theory]
    [InlineData("last_used_at", 31)] // idle longer than 30 minutes
    [InlineData("started_at", 481)] // older than 8 hours, though used a minute ago
    public async Task SessionEndsWhenIdleOrTooOld(string column, int minutesAgo)
    {
        var (id, username) = await CreateAccountAsync();
        var (_, key) = await SignInAsync(username, Password);

        await ExecuteAsync(
            $"UPDATE app.sessions SET {column} = DATEADD(MINUTE, -@minutesAgo, SYSUTCDATETIME()) WHERE account_id = @id",
            new { id, minutesAgo }
        );

        Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(key)).StatusCode);
    }

    [Fact]
    public async Task UseMovesTheTimeOfLastUseAtMostOnceAMinute()
    {
        var (id, username) = await CreateAccountAsync();
        var (_, key) = await SignInAsync(username, Password);
        await using var db = new SqlConnection(api.ConnectionString);

        await ExecuteAsync(
            "UPDATE app.sessions SET last_used_at = DATEADD(MINUTE, -5, SYSUTCDATETIME()) WHERE account_id = @id",
            new { id }
        );
        Assert.Equal(HttpStatusCode.OK, (await MeAsync(key)).StatusCode);
        var moved = await db.QuerySingleAsync<DateTime>(
            "SELECT last_used_at FROM app.sessions WHERE account_id = @id",
            new { id }
        );
        Assert.True(moved > DateTime.UtcNow.AddMinutes(-1));

        Assert.Equal(HttpStatusCode.OK, (await MeAsync(key)).StatusCode);
        Assert.Equal(
            moved,
            await db.QuerySingleAsync<DateTime>(
                "SELECT last_used_at FROM app.sessions WHERE account_id = @id",
                new { id }
            )
        );
    }
}
