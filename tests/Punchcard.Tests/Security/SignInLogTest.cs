using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Security;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Security;

/// <summary>audit.sign_in_log: every sign-in attempt over HTTP with its result, never a password or a typed username.</summary>
[Collection(ApiCollection.Name)]
public sealed class SignInLogTest(ApiFactory api)
{
    private const string WrongPassword = "wrong-password";
    private const string Browser = "PunchcardTest/1.0";

    private async Task<HttpStatusCode> SignInAsync(string username, string password)
    {
        using var client = api.Client();
        client.DefaultRequestHeaders.UserAgent.ParseAdd(Browser);
        var response = await client.PostAsJsonAsync(
            ApiEndpoints.Auth.SignIn,
            new SignIn.Request(username, password),
            Ct
        );
        return response.StatusCode;
    }

    private Task<string[]> ResultsAsync(long accountId) =>
        api.QueryAsync<string>(
            "SELECT result FROM audit.sign_in_log WHERE account_id = @accountId ORDER BY id",
            new { accountId }
        );

    private async Task<(long Id, string Username)> NewAccountAsync()
    {
        var username = TestAccounts.NewUsername("log");
        return (await api.CreateAccountAsync(username, Ct), username);
    }

    [Fact]
    public async Task ASignInIsRecordedWithItsSessionAndBrowser()
    {
        var (id, username) = await NewAccountAsync();

        Assert.Equal(HttpStatusCode.OK, await SignInAsync(username, TestAccounts.Password));

        var (result, sessionAccount, userAgent, traceId) = await api.QuerySingleAsync<(string, long, string, string?)>(
            """
            SELECT l.result, s.account_id, l.user_agent, l.trace_id
            FROM audit.sign_in_log AS l JOIN app.sessions AS s ON s.id = l.session_id
            WHERE l.account_id = @id
            """,
            new { id }
        );
        Assert.Equal((SignInResult.SignedIn, id, Browser), (result, sessionAccount, userAgent));
        Assert.False(string.IsNullOrEmpty(traceId));
    }

    [Fact]
    public async Task EveryFailedAttemptIsRecordedAndTheLockOnTheAttemptThatMadeIt()
    {
        var (id, username) = await NewAccountAsync();

        for (var i = 0; i < 5; i++)
            await SignInAsync(username, WrongPassword);
        await SignInAsync(username, TestAccounts.Password);

        var results = await ResultsAsync(id);
        var locks = await api.QueryAsync<bool>(
            "SELECT CAST(IIF(locked_until IS NULL, 0, 1) AS bit) FROM audit.sign_in_log WHERE account_id = @id ORDER BY id",
            new { id }
        );

        string[] expectedResults = [.. Enumerable.Repeat(SignInResult.WrongPassword, 5), SignInResult.Locked];
        bool[] expectedLocks = [false, false, false, false, true, false];
        Assert.Equal(expectedResults, results);
        Assert.Equal(expectedLocks, locks);
    }

    [Fact]
    public async Task ABlockedAccountIsRecordedAsNotActive()
    {
        var (id, username) = await NewAccountAsync();
        await api.ExecuteSqlAsync("UPDATE app.accounts SET status = 'disabled' WHERE id = @id", new { id });

        Assert.Equal(HttpStatusCode.Unauthorized, await SignInAsync(username, TestAccounts.Password));

        Assert.Equal([SignInResult.NotActive], await ResultsAsync(id));
    }

    [Fact]
    public async Task AnUnknownUsernameIsRecordedWithoutTheTypedText()
    {
        // People type their password into the username field: the text must not reach the log.
        var typed = TestAccounts.NewUsername("a-password-typed-as-username");
        var before = await api.QuerySingleAsync<long>("SELECT ISNULL(MAX(id), 0) FROM audit.sign_in_log");

        Assert.Equal(HttpStatusCode.Unauthorized, await SignInAsync(typed, WrongPassword));

        var rows = await api.QuerySingleAsync<string>(
            "SELECT (SELECT * FROM audit.sign_in_log WHERE id > @before FOR JSON PATH)",
            new { before }
        );
        Assert.Contains($"\"result\":\"{SignInResult.UnknownUser}\"", rows);
        Assert.DoesNotContain("account_id", rows);
        Assert.DoesNotContain(typed, rows);
        Assert.DoesNotContain(WrongPassword, rows);
    }
}
