using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Security;

/// <summary>
/// Locking sign-in after wrong passwords (docs/domain.md: after 5 wrong passwords in a row, signing in waits 15 minutes),
/// over HTTP on SQL Server with the default options.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class SignInLockTest(ApiFactory api)
{
    private const string WrongPassword = "wrong-password";

    private async Task<HttpResponseMessage> SignInAsync(string username, string password, HttpClient? client = null) =>
        await (client ?? api.Client()).PostAsJsonAsync(
            ApiEndpoints.Auth.SignIn,
            new SignIn.Request(username, password),
            Ct
        );

    private async Task WrongAsync(string username, int times)
    {
        for (var i = 0; i < times; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(username, WrongPassword)).StatusCode);
    }

    private Task<(int FailedAttempts, DateTime? LockedUntil)> StateAsync(long id) =>
        api.QuerySingleAsync<(int, DateTime?)>(
            "SELECT failed_attempts, locked_until FROM app.accounts WHERE id = @id",
            new { id }
        );

    private static async Task<string?> TitleAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return problem.RootElement.GetProperty("title").GetString();
    }

    private async Task<(long Id, string Username)> NewAccountAsync()
    {
        var username = TestAccounts.NewUsername("lock");
        return (await api.CreateAccountAsync(username, Ct), username);
    }

    [Fact]
    public async Task FourWrongPasswordsThenTheRightOneSignsInAndStartsTheCountAgain()
    {
        var (id, username) = await NewAccountAsync();

        await WrongAsync(username, 4);
        Assert.Equal((4, (DateTime?)null), await StateAsync(id));

        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(username, TestAccounts.Password)).StatusCode);
        Assert.Equal((0, (DateTime?)null), await StateAsync(id));
    }

    [Fact]
    public async Task FiveWrongPasswordsLockEvenTheRightOneFor15Minutes()
    {
        var (id, username) = await NewAccountAsync();
        var wrong = await SignInAsync(username, WrongPassword);

        await WrongAsync(username, 4);

        var (failedAttempts, lockedUntil) = await StateAsync(id);
        Assert.Equal(0, failedAttempts);
        Assert.InRange(lockedUntil!.Value, DateTime.UtcNow.AddMinutes(14), DateTime.UtcNow.AddMinutes(16));

        // The same answer as a wrong password: it does not tell that the account exists and is locked.
        var locked = await SignInAsync(username, TestAccounts.Password);
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.Equal(await TitleAsync(wrong), await TitleAsync(locked));

        await api.ExecuteSqlAsync(
            "UPDATE app.accounts SET locked_until = DATEADD(second, -1, SYSUTCDATETIME()) WHERE id = @id",
            new { id }
        );
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(username, TestAccounts.Password)).StatusCode);
    }

    [Fact]
    public async Task WrongPasswordsWhileLockedNeitherCountNorExtendTheLock()
    {
        var (id, username) = await NewAccountAsync();
        await WrongAsync(username, 5);
        var locked = await StateAsync(id);

        await WrongAsync(username, 3);

        Assert.Equal(locked, await StateAsync(id));
    }

    [Fact]
    public async Task TheLockDoesNotEndAnOpenSession()
    {
        var (_, username) = await NewAccountAsync();
        using var person = api.Client();
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(username, TestAccounts.Password, person)).StatusCode);

        await WrongAsync(username, 5);

        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync(ApiEndpoints.Auth.Me, Ct)).StatusCode);
    }

    [Fact]
    public async Task WrongPasswordsAtOnceLockOnce()
    {
        var (id, username) = await NewAccountAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => SignInAsync(username, WrongPassword)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode));
        var (failedAttempts, lockedUntil) = await StateAsync(id);
        Assert.NotNull(lockedUntil);
        Assert.Equal(0, failedAttempts);
        // The lock is a recorded change, once; the counting before it is not (app.tr_accounts_audit).
        Assert.Equal(
            1,
            await api.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM audit.change_log WHERE table_name = 'app.accounts' AND row_id = @id AND action = 'update'",
                new { id }
            )
        );
    }

    [Fact]
    public async Task AnUnknownUsernameCountsNothingAndFails()
    {
        var response = await SignInAsync(TestAccounts.NewUsername("nobody"), WrongPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
