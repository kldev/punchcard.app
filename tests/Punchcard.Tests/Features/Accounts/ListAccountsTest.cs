using System.Data;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Persistence.Read;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Accounts;

[Collection(ApiCollection.Name)]
public sealed class ListAccountsTest(ApiFactory api)
{
    /// <summary>Three accounts under a prefix no other test uses: {prefix}.a, {prefix}.b (blocked), {prefix}.c.</summary>
    private async Task<string> CreateAccountsAsync()
    {
        var prefix = $"l{Guid.NewGuid():N}"[..12];
        foreach (var name in new[] { "c", "a", "b" })
            await api.CreateAccountAsync($"{prefix}.{name}", Ct);
        await api.ExecuteSqlAsync(
            "UPDATE app.accounts SET status = 'blocked' WHERE username = @username",
            new { username = $"{prefix}.b" }
        );
        return prefix;
    }

    private async Task<SliceResponse<ListAccounts.Response>> GetAsync(string query)
    {
        var response = await (await api.SignedInClientAsync(Ct, AccountRole.Owner)).GetAsync(
            $"{ApiEndpoints.Accounts.List}?{query}",
            Ct
        );
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SliceResponse<ListAccounts.Response>>(Ct))!;
    }

    private static string[] Names(SliceResponse<ListAccounts.Response> slice, string prefix) =>
        slice.Content.Select(a => a.Username[(prefix.Length + 1)..]).ToArray();

    [Fact]
    public async Task SearchReturnsSlicesInUsernameOrder()
    {
        var prefix = await CreateAccountsAsync();

        var first = await GetAsync($"search={prefix.ToLowerInvariant()}&pageSize=2");
        var second = await GetAsync($"search={prefix}&pageSize=2&page=2");

        Assert.Equal(["a", "b"], Names(first, prefix));
        Assert.True(first.HasMore);
        Assert.Equal(["c"], Names(second, prefix));
        Assert.False(second.HasMore);
    }

    [Fact]
    public async Task StatusFilterAndDescendingOrder()
    {
        var prefix = await CreateAccountsAsync();

        var blocked = await GetAsync($"search={prefix}&status=blocked");
        var active = await GetAsync($"search={prefix}&status=active&dir=desc");
        var both = await GetAsync($"search={prefix}&status=active&status=blocked");

        Assert.Equal(["b"], Names(blocked, prefix));
        Assert.Equal("blocked", blocked.Content[0].Status);
        Assert.Equal(["c", "a"], Names(active, prefix));
        Assert.Equal(3, both.Content.Count);
    }

    [Fact]
    public async Task GivesTheEmployeeAndRolesInOrder()
    {
        var username = TestAccounts.NewUsername("lroles");
        var employeeId = await api.CreateEmployeeAsync(username, Ct);
        var accountId = await api.CreateAccountForAsync(employeeId, username, Ct);
        await api.AddRoleAsync(accountId, AccountRole.Owner, Ct);
        await api.AddRoleAsync(accountId, AccountRole.Manager, Ct);

        var account = Assert.Single((await GetAsync($"search={username}")).Content);

        Assert.Equal(employeeId, account.EmployeeId);
        Assert.Equal([AccountRole.Employee, AccountRole.Manager, AccountRole.Owner], account.Roles);
    }

    [Fact]
    public async Task DefaultSliceHasNoPasswordHash()
    {
        await CreateAccountsAsync();

        var response = await (await api.SignedInClientAsync(Ct, AccountRole.Owner)).GetAsync(
            ApiEndpoints.Accounts.List,
            Ct
        );
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync(Ct);

        Assert.True(
            JsonDocument.Parse(body).RootElement.GetProperty("content").GetArrayLength() <= Slices.DefaultPageSize
        );
        Assert.DoesNotContain("secret-hash", body);
        Assert.DoesNotContain("hash", body, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData]
    [InlineData(AccountRole.Manager)]
    public async Task OnlyAnOwnerReadsTheList(params string[] roles)
    {
        var response = await (await api.SignedInClientAsync(Ct, roles)).GetAsync(ApiEndpoints.Accounts.List, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("51300", await Projects.ProjectTests.ProblemsAsync(response));
    }

    [Fact]
    public async Task WithoutASessionTheListIs401()
    {
        var response = await api.Client().GetAsync(ApiEndpoints.Accounts.List, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("pageSize=101", "PageSize")]
    [InlineData("pageSize=0", "PageSize")]
    [InlineData("page=0", "Page")]
    [InlineData("sort=password_hash", "Sort")]
    [InlineData("dir=up", "Dir")]
    [InlineData("status=active&status=disabled", "Status")]
    public async Task InvalidQueryIsBadRequestNamingTheField(string query, string field)
    {
        var response = await (await api.SignedInClientAsync(Ct, AccountRole.Owner)).GetAsync(
            $"{ApiEndpoints.Accounts.List}?{query}",
            Ct
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.GetProperty("errors");
        Assert.Contains(errors.EnumerateObject(), e => e.Name.Equals(field, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ReadModelMapsNoTableAndRefusesToSave()
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReadDbContext>();

        // Views and table functions only: an entity has no key and no table.
        Assert.All(db.Model.GetEntityTypes(), e =>
        {
            Assert.Null(e.FindPrimaryKey());
            Assert.Null(e.GetTableName());
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Ct));
    }
}
