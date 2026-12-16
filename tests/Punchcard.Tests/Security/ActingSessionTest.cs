using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Security;

/// <summary>
/// app.session_check while an owner acts as another account: the request's person is that account with its roles; the
/// session lives and dies with the owner's account.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ActingSessionTest(ApiFactory api)
{
    private sealed record Owner(HttpClient Client, long AccountId, long SessionId) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }

    /// <summary>A signed-in owner whose session acts as the account, set straight in the table.</summary>
    private async Task<Owner> ActingOwnerAsync(long accountId)
    {
        var username = TestAccounts.NewUsername("owner");
        var ownerId = await api.CreateAccountAsync(username, Ct);
        await api.AddRoleAsync(ownerId, AccountRole.Owner, Ct);
        var client = api.Client();
        (
            await client.PostAsJsonAsync(
                ApiEndpoints.Auth.SignIn,
                new SignIn.Request(username, TestAccounts.Password),
                Ct
            )
        ).EnsureSuccessStatusCode();
        var sessionId = await api.QuerySingleAsync<long>(
            "SELECT MAX(id) FROM app.sessions WHERE account_id = @ownerId",
            new { ownerId }
        );
        await api.ExecuteSqlAsync(
            "UPDATE app.sessions SET acting_as_account_id = @accountId WHERE id = @sessionId",
            new { accountId, sessionId }
        );
        return new Owner(client, ownerId, sessionId);
    }

    private static async Task<Me.Response?> MeAsync(HttpClient client)
    {
        var response = await client.GetAsync(ApiEndpoints.Auth.Me, Ct);
        return response.StatusCode == HttpStatusCode.OK
            ? await response.Content.ReadFromJsonAsync<Me.Response>(Ct)
            : null;
    }

    [Fact]
    public async Task ThePersonIsTheOtherAccountWithItsRoles()
    {
        var other = await api.CreateAccountAsync(TestAccounts.NewUsername("other"), Ct);
        await api.AddRoleAsync(other, AccountRole.Manager, Ct);
        using var owner = await ActingOwnerAsync(other);

        var me = await MeAsync(owner.Client);

        Assert.Equal(other, me!.Id);
        Assert.Equal([AccountRole.Employee, AccountRole.Manager], me.Roles.Order());
    }

    [Fact]
    public async Task ABlockedOrTemporaryPasswordOfTheOtherAccountDoesNotStopTheOwner()
    {
        var other = await api.CreateAccountAsync(TestAccounts.NewUsername("other"), Ct);
        await api.ExecuteSqlAsync(
            "UPDATE app.accounts SET status = 'blocked', must_change_password = 1 WHERE id = @other",
            new { other }
        );
        using var owner = await ActingOwnerAsync(other);

        var me = await MeAsync(owner.Client);
        var week = await owner.Client.GetAsync(ApiEndpoints.Hours.WeekOf(new DateOnly(2026, 10, 5)), Ct);

        Assert.Equal((other, false), (me!.Id, me.MustChangePassword));
        Assert.Equal(HttpStatusCode.OK, week.StatusCode);
    }

    [Fact]
    public async Task BlockingTheOwnerEndsTheSession()
    {
        var other = await api.CreateAccountAsync(TestAccounts.NewUsername("other"), Ct);
        using var owner = await ActingOwnerAsync(other);

        await api.ExecuteSqlAsync(
            "UPDATE app.accounts SET status = 'blocked' WHERE id = @id",
            new { id = owner.AccountId }
        );

        Assert.Null(await MeAsync(owner.Client));
    }

    [Fact]
    public async Task AnOwnerWhoIsNoLongerAnOwnerIsThemselfAgain()
    {
        var other = await api.CreateAccountAsync(TestAccounts.NewUsername("other"), Ct);
        using var owner = await ActingOwnerAsync(other);

        await api.ExecuteSqlAsync(
            "DELETE app.account_roles WHERE account_id = @id AND role = 'owner'",
            new { id = owner.AccountId }
        );

        Assert.Equal(owner.AccountId, (await MeAsync(owner.Client))!.Id);
    }
}
