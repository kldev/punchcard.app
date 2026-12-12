using System.Data;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Persistence;
using Punchcard.Api.Persistence.Read;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Accounts;

[Collection(ApiCollection.Name)]
public sealed class ListAccountsTest(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Three accounts under a prefix no other test uses: {prefix}.a, {prefix}.b (disabled), {prefix}.c.</summary>
    private async Task<string> CreateAccountsAsync()
    {
        var prefix = $"L{Guid.NewGuid():N}"[..12];
        await using var db = new SqlConnection(api.ConnectionString);
        var systemId = await db.QuerySingleAsync<long>("SELECT id FROM app.accounts WHERE username = N'system'");
        foreach (var name in new[] { "c", "a", "b" })
            await db.ExecuteAsync(
                new CommandDefinition(
                    "app.accounts_create",
                    new DynamicParameters()
                        .Id("user_id", systemId)
                        .Text("username", $"{prefix}.{name}", 100)
                        .Code("password_hash", "secret-hash", 255)
                        .Output("new_user_id", DbType.Int64)
                        .Output("problems", DbType.String, -1),
                    commandType: CommandType.StoredProcedure,
                    cancellationToken: Ct
                )
            );
        // No procedure disables an account yet.
        await db.ExecuteAsync(
            "UPDATE app.accounts SET status = 'disabled' WHERE username = @u",
            new { u = $"{prefix}.b" }
        );
        return prefix;
    }

    private async Task<SliceResponse<ListAccounts.Response>> GetAsync(string query)
    {
        var response = await (await api.SignedInClientAsync(Ct)).GetAsync($"{ApiEndpoints.Accounts}?{query}", Ct);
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

        var disabled = await GetAsync($"search={prefix}&status=disabled");
        var active = await GetAsync($"search={prefix}&status=active&dir=desc");
        var both = await GetAsync($"search={prefix}&status=active&status=disabled");

        Assert.Equal(["b"], Names(disabled, prefix));
        Assert.Equal("disabled", disabled.Content[0].Status);
        Assert.Equal(["c", "a"], Names(active, prefix));
        Assert.Equal(3, both.Content.Count);
    }

    [Fact]
    public async Task DefaultSliceHasNoPasswordHash()
    {
        await CreateAccountsAsync();

        var response = await (await api.SignedInClientAsync(Ct)).GetAsync(ApiEndpoints.Accounts, Ct);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync(Ct);

        Assert.True(
            JsonDocument.Parse(body).RootElement.GetProperty("content").GetArrayLength() <= Slices.DefaultPageSize
        );
        Assert.DoesNotContain("secret-hash", body);
        Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task WithoutASessionTheListIs401()
    {
        var response = await api.Client().GetAsync(ApiEndpoints.Accounts, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("pageSize=101", "PageSize")]
    [InlineData("pageSize=0", "PageSize")]
    [InlineData("page=0", "Page")]
    [InlineData("sort=password_hash", "Sort")]
    [InlineData("dir=up", "Dir")]
    [InlineData("status=active&status=blocked", "Status")]
    public async Task InvalidQueryIsBadRequestNamingTheField(string query, string field)
    {
        var response = await (await api.SignedInClientAsync(Ct)).GetAsync($"{ApiEndpoints.Accounts}?{query}", Ct);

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
