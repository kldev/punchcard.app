using System.Net;
using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Security;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Security;

/// <summary>Sign-in, the session of every request, sign-out and the ways a session ends, on SQL Server.</summary>
[Collection(ApiCollection.Name)]
public sealed class SessionTest(ApiFactory api)
{
    // No cookie container: the tests read Set-Cookie and send the key themselves.
    private HttpClient Client() => api.Client(handleCookies: false);

    private async Task<(long Id, string Username)> CreateAccountAsync()
    {
        var username = TestAccounts.NewUsername("session");
        return (await api.CreateAccountAsync(username, Ct), username);
    }

    private async Task<(HttpResponseMessage Response, string? Key)> SignInAsync(string username, string password)
    {
        var response = await Client()
            .PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(username, password), Ct);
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

    private Task<HttpResponseMessage> MeAsync(string? key) => SendAsync(HttpMethod.Get, ApiEndpoints.Auth.Me, key);

    [Fact]
    public async Task SignInGivesAnHttpOnlyCookieWhoseSessionIsThePersonOfTheNextRequest()
    {
        var (id, username) = await CreateAccountAsync();

        var (response, key) = await SignInAsync(username, TestAccounts.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookie = response.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith(SessionCookie.Name));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(43, key!.Length);

        var me = await MeAsync(key);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var person = (await me.Content.ReadFromJsonAsync<Me.Response>(Ct))!;
        Assert.Equal((id, username), (person.Id, person.Username));
        Assert.Equal([AccountRole.Employee], person.Roles);

        // The database holds the hash of the key, never the key.
        Assert.Equal(
            SessionKeys.Hash(key),
            await api.QuerySingleAsync<byte[]>("SELECT key_hash FROM app.sessions WHERE account_id = @id", new { id })
        );
        Assert.NotNull(
            await api.QuerySingleAsync<DateTime?>("SELECT last_sign_in_at FROM app.accounts WHERE id = @id", new { id })
        );
    }

    [Theory]
    [InlineData(false, "wrong-password")]
    [InlineData(true, TestAccounts.Password)]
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
        var (_, key) = await SignInAsync(username, TestAccounts.Password);

        var response = await SendAsync(HttpMethod.Post, ApiEndpoints.Auth.SignOut, key);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), v => v.StartsWith($"{SessionCookie.Name}=;"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(key)).StatusCode);
    }

    [Fact]
    public async Task DisabledAccountLosesItsSessionAtTheNextRequestAndCannotSignIn()
    {
        var (id, username) = await CreateAccountAsync();
        var (_, key) = await SignInAsync(username, TestAccounts.Password);
        Assert.Equal(HttpStatusCode.OK, (await MeAsync(key)).StatusCode);

        await api.ExecuteSqlAsync("UPDATE app.accounts SET status = 'disabled' WHERE id = @id", new { id });

        Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(key)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await SignInAsync(username, TestAccounts.Password)).Response.StatusCode
        );
    }

    [Theory]
    [InlineData("last_used_at", 31)] // idle longer than 30 minutes
    [InlineData("started_at", 481)] // older than 8 hours, though used a minute ago
    public async Task SessionEndsWhenIdleOrTooOld(string column, int minutesAgo)
    {
        var (id, username) = await CreateAccountAsync();
        var (_, key) = await SignInAsync(username, TestAccounts.Password);

        await api.ExecuteSqlAsync(
            $"UPDATE app.sessions SET {column} = DATEADD(MINUTE, -@minutesAgo, SYSUTCDATETIME()) WHERE account_id = @id",
            new { id, minutesAgo }
        );

        Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(key)).StatusCode);
    }

    [Fact]
    public async Task ChangeOfRolesWorksOnTheNextRequestWithoutSigningInAgain()
    {
        var (id, username) = await CreateAccountAsync();
        var (_, key) = await SignInAsync(username, TestAccounts.Password);

        await api
            .Services.GetRequiredService<IServiceScopeFactory>()
            .RunAsync((db, _) => db.CallAsync(new AccountRoleAdd(id, AccountRole.Owner), Ct), Ct);

        var person = (await (await MeAsync(key)).Content.ReadFromJsonAsync<Me.Response>(Ct))!;
        Assert.Equal([AccountRole.Employee, AccountRole.Owner], person.Roles);
    }

    [Fact]
    public async Task UseMovesTheTimeOfLastUseAtMostOnceAMinute()
    {
        var (id, username) = await CreateAccountAsync();
        var (_, key) = await SignInAsync(username, TestAccounts.Password);
        Task<DateTime> LastUsedAt() =>
            api.QuerySingleAsync<DateTime>("SELECT last_used_at FROM app.sessions WHERE account_id = @id", new { id });

        await api.ExecuteSqlAsync(
            "UPDATE app.sessions SET last_used_at = DATEADD(MINUTE, -5, SYSUTCDATETIME()) WHERE account_id = @id",
            new { id }
        );
        Assert.Equal(HttpStatusCode.OK, (await MeAsync(key)).StatusCode);
        var moved = await LastUsedAt();
        Assert.True(moved > DateTime.UtcNow.AddMinutes(-1));

        Assert.Equal(HttpStatusCode.OK, (await MeAsync(key)).StatusCode);
        Assert.Equal(moved, await LastUsedAt());
    }
}
