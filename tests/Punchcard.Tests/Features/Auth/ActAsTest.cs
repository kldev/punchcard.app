using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Auth;

/// <summary>POST and DELETE /api/auth/act-as: an owner acts as another account and returns to themself.</summary>
[Collection(ApiCollection.Name)]
public sealed class ActAsTest(ApiFactory api)
{
    /// <summary>A new account with the roles, signed in; its client and id.</summary>
    private async Task<(HttpClient Client, long Id)> SignedInAsync(params string[] roles)
    {
        var username = TestAccounts.NewUsername("actas");
        var id = await api.CreateAccountAsync(username, Ct);
        foreach (var role in roles)
            await api.AddRoleAsync(id, role, Ct);
        var client = api.Client();
        (
            await client.PostAsJsonAsync(
                ApiEndpoints.Auth.SignIn,
                new SignIn.Request(username, TestAccounts.Password),
                Ct
            )
        ).EnsureSuccessStatusCode();
        return (client, id);
    }

    private static Task<HttpResponseMessage> ActAsAsync(HttpClient client, long accountId) =>
        client.PostAsJsonAsync(ApiEndpoints.Auth.ActAs, new ActAs.Request(accountId), Ct);

    private static async Task<Me.Response> MeAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct))!;

    [Fact]
    public async Task AnOwnerActsAsAnAccountAndReturns()
    {
        var (owner, ownerId) = await SignedInAsync(AccountRole.Owner);
        var otherId = await api.CreateAccountAsync(TestAccounts.NewUsername("other"), Ct);

        var started = await ActAsAsync(owner, otherId);
        var acting = await MeAsync(owner);
        var ended = await owner.DeleteAsync(ApiEndpoints.Auth.ActAs, Ct);
        var back = await MeAsync(owner);
        var again = await owner.DeleteAsync(ApiEndpoints.Auth.ActAs, Ct);

        Assert.Equal(HttpStatusCode.NoContent, started.StatusCode);
        Assert.Equal((otherId, ownerId), (acting.Id, acting.ActedBy?.Id));
        Assert.Equal([AccountRole.Employee], acting.Roles);
        Assert.Equal(HttpStatusCode.NoContent, ended.StatusCode);
        Assert.Equal((ownerId, (Me.ActedBy?)null), (back.Id, back.ActedBy));
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.Equal(
            [(ownerId, (long?)null), (otherId, ownerId), (ownerId, null)], // the repeat is logged too
            await api.QueryAsync<(long, long?)>(
                """
                SELECT user_id, acted_by FROM audit.call_log
                WHERE procedure_name IN ('app.session_act_as', 'app.session_act_end')
                  AND (user_id = @ownerId OR acted_by = @ownerId)
                ORDER BY id
                """,
                new { ownerId }
            )
        );
    }

    [Fact]
    public async Task OnlyAnOwnerNotAsThemselfAndAnAccountThatExists()
    {
        var (manager, _) = await SignedInAsync(AccountRole.Manager);
        var (owner, ownerId) = await SignedInAsync(AccountRole.Owner);
        var otherId = await api.CreateAccountAsync(TestAccounts.NewUsername("other"), Ct);

        var asManager = await ActAsAsync(manager, otherId);
        var self = await ActAsAsync(owner, ownerId);
        var missing = await ActAsAsync(owner, long.MaxValue);

        Assert.Equal(HttpStatusCode.Forbidden, asManager.StatusCode);
        Assert.Equal("51300", await ProjectTests.ProblemsAsync(asManager));
        Assert.Equal(HttpStatusCode.Forbidden, self.StatusCode);
        Assert.Equal("51307", await ProjectTests.ProblemsAsync(self));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("51405", await ProjectTests.ProblemsAsync(missing));
    }

    [Fact]
    public async Task ActingAsSomebodyTheOwnerHasTheirRightsOnly()
    {
        var (owner, _) = await SignedInAsync(AccountRole.Owner);
        var employeeId = await api.CreateAccountAsync(TestAccounts.NewUsername("other"), Ct);
        var otherOwnerId = await api.CreateAccountAsync(TestAccounts.NewUsername("owner"), Ct);
        await api.AddRoleAsync(otherOwnerId, AccountRole.Owner, Ct);

        (await ActAsAsync(owner, employeeId)).EnsureSuccessStatusCode();
        var asEmployee = await ActAsAsync(owner, otherOwnerId); // an employee does not act as anybody
        var project = await owner.GetAsync(ApiEndpoints.Projects.OneOf("PRJ-01"), Ct); // a manager or an owner
        (await owner.DeleteAsync(ApiEndpoints.Auth.ActAs, Ct)).EnsureSuccessStatusCode();
        (await ActAsAsync(owner, otherOwnerId)).EnsureSuccessStatusCode();
        var asOtherOwner = await ActAsAsync(owner, employeeId); // an owner, but the session acts already

        Assert.Equal("51300", await ProjectTests.ProblemsAsync(asEmployee));
        Assert.Equal(HttpStatusCode.Forbidden, project.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, asOtherOwner.StatusCode);
        Assert.Equal("51913", await ProjectTests.ProblemsAsync(asOtherOwner));
    }

    [Fact]
    public async Task ActingAsSomebodyTheOwnerDoesNotChangeTheirPassword()
    {
        var (owner, _) = await SignedInAsync(AccountRole.Owner);
        var otherId = await api.CreateAccountAsync(TestAccounts.NewUsername("other"), Ct);
        (await ActAsAsync(owner, otherId)).EnsureSuccessStatusCode();

        var response = await owner.PutAsJsonAsync(
            ApiEndpoints.Auth.Password,
            new ChangePassword.Request(TestAccounts.Password, "new-password-1"),
            Ct
        );

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("51308", await ProjectTests.ProblemsAsync(response));
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var start = await ActAsAsync(api.Client(), 1);
        var end = await api.Client().DeleteAsync(ApiEndpoints.Auth.ActAs, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, start.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, end.StatusCode);
    }
}
