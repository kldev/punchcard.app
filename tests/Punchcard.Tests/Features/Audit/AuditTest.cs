using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Audit;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Features.Employees;
using Punchcard.Api.Security;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Audit;

/// <summary>
/// GET /api/audit/sign-ins and /api/audit/changes over HTTP, on SQL Server: only an owner, every attempt (also with an
/// unknown username), every change with the fields it changed and the owner who acted, filters and slices.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class AuditTest(ApiFactory api)
{
    private static async Task<SliceResponse<T>> SliceAsync<T>(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SliceResponse<T>>(Ct))!;
    }

    /// <summary>A new account with the roles, signed in; its client and id.</summary>
    private async Task<(HttpClient Client, long Id)> SignedInAsync(params string[] roles)
    {
        var username = TestAccounts.NewUsername("audit");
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

    [Fact]
    public async Task OwnerSeesEveryAttemptAlsoOfAnUnknownUsername()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var username = TestAccounts.NewUsername("tried");
        var id = await api.CreateAccountAsync(username, Ct);
        await api.Client().PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(username, "wrong-1"), Ct);
        var nobody = TestAccounts.NewUsername("nobody");
        await api.Client().PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(nobody, "wrong-1"), Ct);

        var all = await SliceAsync<ListAuditSignIns.Response>(owner, ApiEndpoints.Audit.SignIns + "?pageSize=100");
        var theirs = await SliceAsync<ListAuditSignIns.Response>(owner, $"{ApiEndpoints.Audit.SignIns}?accountId={id}");
        var unknown = await SliceAsync<ListAuditSignIns.Response>(
            owner,
            $"{ApiEndpoints.Audit.SignIns}?result={SignInResult.UnknownUser}"
        );

        var wrong = Assert.Single(theirs.Content);
        Assert.Equal(
            (SignInResult.WrongPassword, username, username),
            (wrong.Result, wrong.Username, wrong.EmployeeName)
        );
        Assert.Contains(all.Content, s => s.Id == wrong.Id);
        Assert.Equal(all.Content.OrderByDescending(s => s.AttemptedAt).ThenByDescending(s => s.Id), all.Content);
        Assert.NotEmpty(unknown.Content);
        Assert.All(unknown.Content, s => Assert.Equal((null, null, null), (s.AccountId, s.Username, s.EmployeeName)));
        Assert.DoesNotContain(all.Content, s => s.Username == nobody);
    }

    [Fact]
    public async Task ARenameIsAnUpdateOfTheNameByItsAuthor()
    {
        var (owner, ownerId) = await SignedInAsync(AccountRole.Owner);
        var employeeId = await api.CreateEmployeeAsync(TestAccounts.NewUsername("renamed"), Ct);
        (
            await owner.PutAsJsonAsync(
                ApiEndpoints.Employees.NameOf(employeeId),
                new RenameEmployee.Request(TestAccounts.NewUsername("new name")),
                Ct
            )
        ).EnsureSuccessStatusCode();

        var mine = await SliceAsync<ListAuditChanges.Response>(
            owner,
            $"{ApiEndpoints.Audit.Changes}?table=app.employees&changedBy={ownerId}"
        );

        var change = Assert.Single(mine.Content);
        Assert.Equal(
            ("app.employees", employeeId, "update", "name", (long?)null),
            (change.Table, change.RowId, change.Action, change.ChangedFields, change.ActedBy)
        );
        owner.Dispose();
    }

    [Fact]
    public async Task AChangeMadeActingAsSomebodyNamesTheOwner()
    {
        var (owner, ownerId) = await SignedInAsync(AccountRole.Owner);
        // another owner, so the account acted as may rename people
        var otherId = await api.CreateAccountAsync(TestAccounts.NewUsername("acted"), Ct);
        await api.AddRoleAsync(otherId, AccountRole.Owner, Ct);
        var employeeId = await api.CreateEmployeeAsync(TestAccounts.NewUsername("renamed"), Ct);

        (
            await owner.PostAsJsonAsync(ApiEndpoints.Auth.ActAs, new ActAs.Request(otherId), Ct)
        ).EnsureSuccessStatusCode();
        (
            await owner.PutAsJsonAsync(
                ApiEndpoints.Employees.NameOf(employeeId),
                new RenameEmployee.Request(TestAccounts.NewUsername("new name")),
                Ct
            )
        ).EnsureSuccessStatusCode();
        var theirs = await SliceAsync<ListAuditChanges.Response>(
            owner,
            $"{ApiEndpoints.Audit.Changes}?changedBy={otherId}"
        );
        (await owner.DeleteAsync(ApiEndpoints.Auth.ActAs, Ct)).EnsureSuccessStatusCode();

        var change = Assert.Single(theirs.Content, c => c.Table == "app.employees");
        Assert.Equal((employeeId, otherId, ownerId), (change.RowId, change.ChangedBy, change.ActedBy));
        Assert.NotNull(change.ActedByUsername);
        owner.Dispose();
    }

    [Fact]
    public async Task SlicesAndPeriod()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var url = ApiEndpoints.Audit.Changes;
        var today = CompanyCalendar.Today(TimeProvider.System);

        var first = await SliceAsync<ListAuditChanges.Response>(owner, $"{url}?pageSize=2");
        var second = await SliceAsync<ListAuditChanges.Response>(owner, $"{url}?pageSize=2&page=2");
        var tomorrow = await SliceAsync<ListAuditChanges.Response>(owner, $"{url}?from={today.AddDays(1):yyyy-MM-dd}");
        var untilToday = await SliceAsync<ListAuditChanges.Response>(owner, $"{url}?to={today:yyyy-MM-dd}&pageSize=1");

        Assert.Equal((2, true), (first.Content.Count, first.HasMore));
        Assert.Empty(first.Content.Select(c => c.Id).Intersect(second.Content.Select(c => c.Id)));
        Assert.Empty(tomorrow.Content);
        Assert.Single(untilToday.Content);
    }

    [Theory]
    [InlineData(null, ApiEndpoints.Audit.SignIns)]
    [InlineData(AccountRole.Manager, ApiEndpoints.Audit.SignIns)]
    [InlineData(null, ApiEndpoints.Audit.Changes)]
    [InlineData(AccountRole.Manager, ApiEndpoints.Audit.Changes)]
    public async Task OnlyAnOwnerReadsTheAudit(string? role, string url)
    {
        using var client = await api.SignedInClientAsync(Ct, role is null ? [] : [role]);

        var response = await client.GetAsync(url, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal(51300, problem.RootElement.GetProperty("problems")[0].GetProperty("number").GetInt32());
    }

    [Theory]
    [InlineData(ApiEndpoints.Audit.SignIns)]
    [InlineData(ApiEndpoints.Audit.Changes)]
    public async Task WithoutSessionIs401(string url)
    {
        var response = await api.Client().GetAsync(url, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(ApiEndpoints.Audit.SignIns, "result=signed_out", "Result")]
    [InlineData(ApiEndpoints.Audit.SignIns, "pageSize=101", "PageSize")]
    [InlineData(ApiEndpoints.Audit.Changes, "table=audit.change_log", "Table")]
    [InlineData(ApiEndpoints.Audit.Changes, "from=2026-10-02&to=2026-10-01", "From")]
    public async Task InvalidQueryIs400ByField(string url, string query, string field)
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);

        var response = await owner.GetAsync($"{url}?{query}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task TheTablesAreThoseWithAnAuditTrigger()
    {
        var audited = await api.QueryAsync<string>(
            """
            SELECT DISTINCT OBJECT_SCHEMA_NAME(parent_id) + N'.' + OBJECT_NAME(parent_id)
            FROM sys.triggers WHERE name LIKE N'tr[_]%[_]audit'
            """
        );

        Assert.Equal(audited.Order(), ListAuditChanges.Tables.Order());
    }
}
