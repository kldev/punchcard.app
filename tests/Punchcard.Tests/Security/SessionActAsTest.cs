using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Security;

/// <summary>app.session_act_as and app.session_act_end straight: an owner acts as another account in their session.</summary>
[Collection(ApiCollection.Name)]
public sealed class SessionActAsTest(ApiFactory api)
{
    /// <summary>A new account with the roles, signed in once; its id and the id of its session.</summary>
    private async Task<(long AccountId, long SessionId)> SignedInAsync(params string[] roles)
    {
        var username = TestAccounts.NewUsername("actas");
        var accountId = await api.CreateAccountAsync(username, Ct);
        foreach (var role in roles)
            await api.AddRoleAsync(accountId, role, Ct);
        using var client = api.Client();
        (
            await client.PostAsJsonAsync(
                ApiEndpoints.Auth.SignIn,
                new SignIn.Request(username, TestAccounts.Password),
                Ct
            )
        ).EnsureSuccessStatusCode();
        var sessionId = await api.QuerySingleAsync<long>(
            "SELECT MAX(id) FROM app.sessions WHERE account_id = @accountId",
            new { accountId }
        );
        return (accountId, sessionId);
    }

    private Task<string> ActAsAsync(long userId, long? sessionId, long accountId) =>
        api.ProcedureAsync("app.session_act_as", userId, new { session_id = sessionId, account_id = accountId });

    private Task<string> ActEndAsync(long userId, long? sessionId) =>
        api.ProcedureAsync("app.session_act_end", userId, new { session_id = sessionId });

    private Task<long?> ActingAsAsync(long sessionId) =>
        api.QuerySingleAsync<long?>(
            "SELECT acting_as_account_id FROM app.sessions WHERE id = @sessionId",
            new { sessionId }
        );

    [Fact]
    public async Task AnOwnerActsAsAnotherAccountAndReturns()
    {
        var (owner, session) = await SignedInAsync(AccountRole.Owner);
        var (other, _) = await SignedInAsync(AccountRole.Owner); // another owner too

        Assert.Equal("", await ActAsAsync(owner, session, other));
        Assert.Equal(other, await ActingAsAsync(session));

        Assert.Equal("", await ActEndAsync(other, session)); // the person of the request is the other account now
        Assert.Null(await ActingAsAsync(session));
        Assert.Equal("", await ActEndAsync(owner, session)); // a repeat is not an error
    }

    [Fact]
    public async Task ABlockedAccountToo()
    {
        var (owner, session) = await SignedInAsync(AccountRole.Owner);
        var other = await api.CreateAccountAsync(TestAccounts.NewUsername("blocked"), Ct);
        await api.ExecuteSqlAsync("UPDATE app.accounts SET status = 'blocked' WHERE id = @other", new { other });

        Assert.Equal("", await ActAsAsync(owner, session, other));
    }

    [Fact]
    public async Task RefusedForANonOwnerOneselfAMissingAccountAndASessionThatActsAlready()
    {
        var (manager, managerSession) = await SignedInAsync(AccountRole.Manager);
        var (owner, session) = await SignedInAsync(AccountRole.Owner);
        var (other, otherSession) = await SignedInAsync();

        Assert.Equal("51300", await ActAsAsync(manager, managerSession, other));
        Assert.Equal("51307", await ActAsAsync(owner, session, owner));
        Assert.Equal("51405", await ActAsAsync(owner, session, long.MaxValue));
        Assert.Equal("51913", await ActAsAsync(owner, otherSession, other)); // not the owner's session
        Assert.Equal("50010", await ActAsAsync(owner, null, other));
        Assert.Equal("", await ActAsAsync(owner, session, other));
        Assert.Equal("51913", await ActAsAsync(owner, session, manager));
        Assert.Equal(other, await ActingAsAsync(session));
    }
}
