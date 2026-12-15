using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Features.Auth;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Accounts;

/// <summary>PUT /api/accounts/{id}/status over HTTP: blocking ends the sessions, unblocking signs in again, refusals.</summary>
[Collection(ApiCollection.Name)]
public sealed class ChangeAccountStatusTest(ApiFactory api)
{
    private static Task<HttpResponseMessage> PutAsync(HttpClient client, long id, string status) =>
        client.PutAsJsonAsync(ApiEndpoints.Accounts.StatusOf(id), new ChangeAccountStatus.Request(status), Ct);

    private async Task<HttpResponseMessage> SignInAsync(HttpClient client, string username) =>
        await client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(username, TestAccounts.Password), Ct);

    private Task<string> StatusAsync(long id) =>
        api.QuerySingleAsync<string>("SELECT status FROM app.accounts WHERE id = @id", new { id });

    private static async Task<int> ProblemNumberAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return problem.RootElement.GetProperty("problems")[0].GetProperty("number").GetInt32();
    }

    [Fact]
    public async Task BlockingEndsTheSessionsAndUnblockingLetsThePersonSignInAgain()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var username = TestAccounts.NewUsername("blocked");
        var id = await api.CreateAccountAsync(username, Ct);
        using var person = api.Client();
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(person, username)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await PutAsync(owner, id, AccountStatus.Blocked)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await PutAsync(owner, id, AccountStatus.Blocked)).StatusCode);

        Assert.Equal(AccountStatus.Blocked, await StatusAsync(id));
        Assert.Equal(
            0,
            await api.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM app.sessions WHERE account_id = @id AND ended_at IS NULL",
                new { id }
            )
        );
        Assert.Equal(HttpStatusCode.Unauthorized, (await person.GetAsync(ApiEndpoints.Auth.Me, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(api.Client(), username)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await PutAsync(owner, id, AccountStatus.Active)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(api.Client(), username)).StatusCode);
        Assert.Equal(
            2,
            await api.QuerySingleAsync<int>(
                """
                SELECT COUNT(*) FROM audit.change_log
                WHERE table_name = 'app.accounts' AND row_id = @id AND action = 'update'
                """,
                new { id }
            )
        );
    }

    [Fact]
    public async Task Refusals()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var me = (await owner.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct))!;
        var other = await api.CreateAccountAsync(TestAccounts.NewUsername("other"), Ct);
        var system = await api.SystemAccountIdAsync();

        var unknown = await PutAsync(owner, other, "disabled");
        var own = await PutAsync(owner, me.Id, AccountStatus.Blocked);
        var missing = await PutAsync(owner, long.MaxValue, AccountStatus.Blocked);
        var systemAccount = await PutAsync(owner, system, AccountStatus.Blocked);

        Assert.Equal((HttpStatusCode.BadRequest, 51058), (unknown.StatusCode, await ProblemNumberAsync(unknown)));
        Assert.Equal((HttpStatusCode.Forbidden, 51303), (own.StatusCode, await ProblemNumberAsync(own)));
        Assert.Equal((HttpStatusCode.NotFound, 51405), (missing.StatusCode, await ProblemNumberAsync(missing)));
        Assert.Equal(
            (HttpStatusCode.NotFound, 51405),
            (systemAccount.StatusCode, await ProblemNumberAsync(systemAccount))
        );
        Assert.Equal(AccountStatus.Active, await StatusAsync(other));
    }

    [Theory]
    [InlineData(null)] // an employee only
    [InlineData(AccountRole.Manager)]
    public async Task WithoutTheOwnerRoleIs403(string? role)
    {
        using var client = await api.SignedInClientAsync(Ct, role is null ? [] : [role]);
        var id = await api.CreateAccountAsync(TestAccounts.NewUsername("notblocked"), Ct);

        var response = await PutAsync(client, id, AccountStatus.Blocked);

        Assert.Equal((HttpStatusCode.Forbidden, 51300), (response.StatusCode, await ProblemNumberAsync(response)));
        Assert.Equal(AccountStatus.Active, await StatusAsync(id));
    }
}
