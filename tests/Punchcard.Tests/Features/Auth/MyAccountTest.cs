using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Features.Auth;
using Punchcard.Tests.Features.Months;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Auth;

/// <summary>My account over HTTP: the person in GET /api/auth/me, one's own sessions and sign-ins.</summary>
[Collection(ApiCollection.Name)]
public sealed class MyAccountTest(ApiFactory api)
{
    private static async Task<HttpClient> SignedInAsync(ApiFactory api, string username)
    {
        var client = api.Client();
        (
            await client.PostAsJsonAsync(
                ApiEndpoints.Auth.SignIn,
                new SignIn.Request(username, TestAccounts.Password),
                Ct
            )
        ).EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<IReadOnlyList<ListMySessions.Response>> SessionsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<IReadOnlyList<ListMySessions.Response>>(ApiEndpoints.Auth.MySessions, Ct))!;

    private Task<string> NameOfAsync(long employeeId) =>
        api.QuerySingleAsync<string>("SELECT name FROM app.employees WHERE id = @employeeId", new { employeeId });

    [Fact]
    public async Task MeGivesThePersonWithTheirSupervisorAndPeople()
    {
        using var boss = await api.PersonAsync();
        using var worker = await api.PersonAsync();
        await api.SuperviseAsync(worker, boss);

        var bossMe = (await boss.Client.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct))!;
        var workerMe = (await worker.Client.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct))!;

        Assert.Equal(boss.EmployeeId, bossMe.Person!.Id);
        Assert.Equal(await NameOfAsync(boss.EmployeeId), bossMe.Person.Name);
        Assert.Equal([await NameOfAsync(worker.EmployeeId)], bossMe.Person.People);
        Assert.Equal(await NameOfAsync(boss.EmployeeId), workerMe.Person!.SupervisorName);
        Assert.Empty(workerMe.Person.People);
    }

    [Fact]
    public async Task SessionsListTheOpenOnesAndEndingOneSignsThatBrowserOut()
    {
        var username = TestAccounts.NewUsername("sessions");
        await api.CreateAccountAsync(username, Ct);
        using var mine = await SignedInAsync(api, username);
        using var other = await SignedInAsync(api, username);

        var sessions = await SessionsAsync(mine);
        Assert.Equal(2, sessions.Count);
        var otherId = Assert.Single(sessions, s => !s.Current).Id;

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await mine.DeleteAsync(ApiEndpoints.Auth.MySessionOf(otherId), Ct)).StatusCode
        );
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync(ApiEndpoints.Auth.Me, Ct)).StatusCode);
        Assert.True(Assert.Single(await SessionsAsync(mine)).Current);

        var again = await mine.DeleteAsync(ApiEndpoints.Auth.MySessionOf(otherId), Ct);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Contains("51407", await again.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task NobodyEndsTheSessionOfAnotherAccount()
    {
        var someone = TestAccounts.NewUsername("someone");
        await api.CreateAccountAsync(someone, Ct);
        using var theirs = await SignedInAsync(api, someone);
        var theirId = Assert.Single(await SessionsAsync(theirs)).Id;
        var me = TestAccounts.NewUsername("other");
        await api.CreateAccountAsync(me, Ct);
        using var mine = await SignedInAsync(api, me);

        var response = await mine.DeleteAsync(ApiEndpoints.Auth.MySessionOf(theirId), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await theirs.GetAsync(ApiEndpoints.Auth.Me, Ct)).StatusCode);
    }

    [Fact]
    public async Task SignInsGiveOnlyOnesOwnAttemptsNewestFirst()
    {
        var username = TestAccounts.NewUsername("attempts");
        await api.CreateAccountAsync(username, Ct);
        await api.Client()
            .PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(username, "wrong-password-1"), Ct);
        using var client = await SignedInAsync(api, username);

        var attempts = (
            await client.GetFromJsonAsync<SliceResponse<ListSignIns.Response>>(ApiEndpoints.Auth.MySignIns, Ct)
        )!;

        Assert.Equal(["signed_in", "wrong_password"], attempts.Content.Select(a => a.Result));
    }
}
