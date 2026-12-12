using System.Data;
using System.Net.Http.Json;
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

    [Fact]
    public async Task ListReturnsAccountsWithoutThePasswordHash()
    {
        var username = $"list.{Guid.NewGuid():N}"[..30];
        await using (var db = new SqlConnection(api.ConnectionString))
        {
            var systemId = await db.QuerySingleAsync<long>("SELECT id FROM accounts WHERE username = N'system'");
            await db.ExecuteAsync(
                new CommandDefinition(
                    "accounts_create",
                    new DynamicParameters()
                        .Id("user_id", systemId)
                        .Text("username", username, 100)
                        .Code("password_hash", "secret-hash", 255)
                        .Output("new_user_id", DbType.Int64)
                        .Output("problems", DbType.String, -1),
                    commandType: CommandType.StoredProcedure,
                    cancellationToken: Ct
                )
            );
        }

        var response = await api.CreateClient().GetAsync(ApiEndpoints.Accounts, Ct);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync(Ct);
        var accounts = await response.Content.ReadFromJsonAsync<List<ListAccounts.Response>>(Ct);

        var account = Assert.Single(accounts!, a => a.Username == username);
        Assert.Equal("active", account.Status);
        Assert.Equal(0, account.FailedAttempts);
        Assert.Contains(accounts!, a => a.Username == "system");
        Assert.Equal(accounts!.Select(a => a.Username).Order(StringComparer.Ordinal), accounts.Select(a => a.Username));
        Assert.DoesNotContain("secret-hash", body);
        Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReadModelMapsOnlyViewsAndRefusesToSave()
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReadDbContext>();

        Assert.All(
            db.Model.GetEntityTypes(),
            e =>
            {
                Assert.Null(e.FindPrimaryKey());
                Assert.Null(e.GetTableName());
                Assert.NotNull(e.GetViewName() ?? e.GetFunctionName());
            }
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Ct));
    }
}
