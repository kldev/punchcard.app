using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Features.Auth;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Accounts;

/// <summary>
/// PUT /api/accounts/{id}/password over HTTP: a temporary password ends the sessions and lifts a lock; until the person
/// changes it, only who-am-I, the change and signing out answer.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ResetPasswordTest(ApiFactory api)
{
    private const string Temporary = "temporary1";
    private const string NewPassword = "my-own-password-2";

    private static Task<HttpResponseMessage> ResetAsync(HttpClient client, long id, string password) =>
        client.PutAsJsonAsync(ApiEndpoints.Accounts.PasswordOf(id), new ResetPassword.Request(password), Ct);

    private async Task<HttpResponseMessage> SignInAsync(HttpClient client, string username, string password) =>
        await client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(username, password), Ct);

    /// <summary>The numbers of the problems, as "51051,51057".</summary>
    private static async Task<string> ProblemNumbersAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return string.Join(
            ",",
            problem.RootElement.GetProperty("problems").EnumerateArray().Select(p => p.GetProperty("number").GetInt32())
        );
    }

    /// <summary>An endpoint every signed-in person may call.</summary>
    private static readonly string MyHours =
        ApiEndpoints.Reports.MyHours + ApiEndpoints.Reports.Period(new(2026, 1, 1), new(2026, 1, 31));

    [Fact]
    public async Task TemporaryPasswordAllowsOnlyItsChangeUntilItIsChanged()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var username = TestAccounts.NewUsername("forgot");
        var id = await api.CreateAccountAsync(username, Ct);
        using var before = api.Client();
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(before, username, TestAccounts.Password)).StatusCode);
        await api.ExecuteSqlAsync(
            "UPDATE app.accounts SET failed_attempts = 5, locked_until = DATEADD(MINUTE, 15, SYSUTCDATETIME()) WHERE id = @id",
            new { id }
        );

        Assert.Equal(HttpStatusCode.NoContent, (await ResetAsync(owner, id, Temporary)).StatusCode);

        // The old session ended, the old password is gone, the lock is lifted.
        Assert.Equal(HttpStatusCode.Unauthorized, (await before.GetAsync(ApiEndpoints.Auth.Me, Ct)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await SignInAsync(api.Client(), username, TestAccounts.Password)).StatusCode
        );
        using var person = api.Client();
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(person, username, Temporary)).StatusCode);

        // Until the change: who am I answers and says so, anything else is 403 51306.
        Assert.True((await person.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct))!.MustChangePassword);
        var list = await person.GetAsync(MyHours, Ct);
        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal("51306", await ProblemNumbersAsync(list));

        var change = await person.PutAsJsonAsync(
            ApiEndpoints.Auth.Password,
            new ChangePassword.Request(Temporary, NewPassword),
            Ct
        );

        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        Assert.False((await person.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct))!.MustChangePassword);
        Assert.Equal(HttpStatusCode.OK, (await person.GetAsync(MyHours, Ct)).StatusCode);
    }

    [Fact]
    public async Task Refusals()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var me = (await owner.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct))!;
        var id = await api.CreateAccountAsync(TestAccounts.NewUsername("reset"), Ct);

        var weak = await ResetAsync(owner, id, "short");
        var own = await ResetAsync(owner, me.Id, Temporary);
        var missing = await ResetAsync(owner, long.MaxValue, Temporary);
        var system = await ResetAsync(owner, await api.SystemAccountIdAsync(), Temporary);

        Assert.Equal((HttpStatusCode.BadRequest, "51051,51057"), (weak.StatusCode, await ProblemNumbersAsync(weak)));
        Assert.Equal((HttpStatusCode.Forbidden, "51305"), (own.StatusCode, await ProblemNumbersAsync(own)));
        Assert.Equal((HttpStatusCode.NotFound, "51405"), (missing.StatusCode, await ProblemNumbersAsync(missing)));
        Assert.Equal((HttpStatusCode.NotFound, "51405"), (system.StatusCode, await ProblemNumbersAsync(system)));
    }

    [Theory]
    [InlineData(null)] // an employee only
    [InlineData(AccountRole.Manager)]
    public async Task WithoutTheOwnerRoleIs403(string? role)
    {
        using var client = await api.SignedInClientAsync(Ct, role is null ? [] : [role]);
        var username = TestAccounts.NewUsername("notreset");
        var id = await api.CreateAccountAsync(username, Ct);

        var response = await ResetAsync(client, id, Temporary);

        Assert.Equal((HttpStatusCode.Forbidden, "51300"), (response.StatusCode, await ProblemNumbersAsync(response)));
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(api.Client(), username, TestAccounts.Password)).StatusCode);
    }

    [Fact]
    public async Task CallLogKeepsNeitherThePasswordNorItsHash()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var id = await api.CreateAccountAsync(TestAccounts.NewUsername("resetlog"), Ct);
        Assert.Equal(HttpStatusCode.NoContent, (await ResetAsync(owner, id, Temporary)).StatusCode);

        var hash = await api.QuerySingleAsync<string>(
            "SELECT password_hash FROM app.accounts WHERE id = @id",
            new { id }
        );
        var parameters = await api.QuerySingleAsync<string>(
            """
            SELECT TOP (1) parameters FROM audit.call_log
            WHERE procedure_name = N'app.account_password_reset' AND parameters LIKE N'%"account_id":' + CAST(@id AS nvarchar(20)) + N',%'
            ORDER BY id DESC
            """,
            new { id }
        );
        Assert.DoesNotContain(hash, parameters);
        Assert.DoesNotContain(Temporary, parameters);
    }
}
