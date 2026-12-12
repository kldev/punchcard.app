using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Accounts;

/// <summary>
/// PUT and DELETE /api/accounts/{id}/roles/{role} over HTTP, on SQL Server: only an owner, the refusals of the procedures,
/// the change seen on the next request and who removed a role in the audit.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class AccountRolesTest(ApiFactory api)
{
    private static Task<HttpResponseMessage> AddAsync(HttpClient client, long id, string role) =>
        client.PutAsync(ApiEndpoints.Accounts.RoleOf(id, role), null, Ct);

    private static Task<HttpResponseMessage> RemoveAsync(HttpClient client, long id, string role) =>
        client.DeleteAsync(ApiEndpoints.Accounts.RoleOf(id, role), Ct);

    private static async Task<Me.Response> MeAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct))!;

    private static async Task<int> ProblemNumberAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return problem.RootElement.GetProperty("problems")[0].GetProperty("number").GetInt32();
    }

    private async Task<(long Id, string Username)> NewAccountAsync()
    {
        var username = TestAccounts.NewUsername("roles");
        return (await api.CreateAccountAsync(username, Ct), username);
    }

    [Fact]
    public async Task OwnerGivesAndTakesARoleSeenOnTheNextRequest()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        using var employee = await api.SignedInClientAsync(Ct);
        var target = await MeAsync(employee);

        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(owner, target.Id, AccountRole.Manager)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(owner, target.Id, AccountRole.Manager)).StatusCode);
        Assert.Equal([AccountRole.Employee, AccountRole.Manager], (await MeAsync(employee)).Roles);

        Assert.Equal(HttpStatusCode.NoContent, (await RemoveAsync(owner, target.Id, AccountRole.Manager)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await RemoveAsync(owner, target.Id, AccountRole.Manager)).StatusCode);
        Assert.Equal([AccountRole.Employee], (await MeAsync(employee)).Roles);
    }

    [Fact]
    public async Task TheAuditKnowsWhoRemovedTheRole()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var ownerId = (await MeAsync(owner)).Id;
        var (id, _) = await NewAccountAsync();
        await api.AddRoleAsync(id, AccountRole.Manager, Ct);
        var roleId = await api.QuerySingleAsync<long>(
            "SELECT id FROM app.account_roles WHERE account_id = @id AND role = 'manager'",
            new { id }
        );

        await RemoveAsync(owner, id, AccountRole.Manager);

        Assert.Equal(
            ownerId,
            await api.QuerySingleAsync<long>(
                """
                SELECT changed_by FROM audit.change_log
                WHERE table_name LIKE '%account_roles' AND row_id = @roleId AND action = 'delete'
                """,
                new { roleId }
            )
        );
    }

    [Theory]
    [InlineData(null)]
    [InlineData(AccountRole.Manager)]
    public async Task OnlyAnOwnerChangesRoles(string? role)
    {
        using var client = await api.SignedInClientAsync(Ct, role is null ? [] : [role]);
        var (id, username) = await NewAccountAsync();

        var added = await AddAsync(client, id, AccountRole.Owner);
        var removed = await RemoveAsync(client, id, AccountRole.Employee);

        Assert.Equal((HttpStatusCode.Forbidden, 51300), (added.StatusCode, await ProblemNumberAsync(added)));
        Assert.Equal((HttpStatusCode.Forbidden, 51300), (removed.StatusCode, await ProblemNumberAsync(removed)));
        Assert.Equal([AccountRole.Employee], await api.RolesAsync(username));
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var (id, _) = await NewAccountAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await AddAsync(api.Client(), id, AccountRole.Owner)).StatusCode);
    }

    [Theory]
    // A text longer than the column, cut by the parameter, would compare equal to owner: refused before the procedure.
    [InlineData("admin")]
    [InlineData("owner                x")]
    public async Task UnknownRoleIs400(string role)
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var (id, username) = await NewAccountAsync();

        var response = await AddAsync(owner, id, role);

        Assert.Equal((HttpStatusCode.BadRequest, 51055), (response.StatusCode, await ProblemNumberAsync(response)));
        Assert.Equal([AccountRole.Employee], await api.RolesAsync(username));
    }

    [Fact]
    public async Task EmployeeRoleStays()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var (id, username) = await NewAccountAsync();

        var response = await RemoveAsync(owner, id, AccountRole.Employee);

        Assert.Equal((HttpStatusCode.BadRequest, 51056), (response.StatusCode, await ProblemNumberAsync(response)));
        Assert.Equal([AccountRole.Employee], await api.RolesAsync(username));
    }

    [Fact]
    public async Task OwnRolesAreNotChanged()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var me = await MeAsync(owner);

        var added = await AddAsync(owner, me.Id, AccountRole.Manager);
        var removed = await RemoveAsync(owner, me.Id, AccountRole.Owner);

        Assert.Equal((HttpStatusCode.Forbidden, 51303), (added.StatusCode, await ProblemNumberAsync(added)));
        Assert.Equal((HttpStatusCode.Forbidden, 51303), (removed.StatusCode, await ProblemNumberAsync(removed)));
        Assert.Equal([AccountRole.Employee, AccountRole.Owner], (await MeAsync(owner)).Roles);
    }

    [Fact]
    public async Task MissingAccountIs404()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);

        var response = await AddAsync(owner, long.MaxValue, AccountRole.Manager);

        Assert.Equal((HttpStatusCode.NotFound, 51404), (response.StatusCode, await ProblemNumberAsync(response)));
    }
}
