using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using Punchcard.Api.Persistence;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Accounts;

[Collection(ApiCollection.Name)]
public sealed class AccountsCreateTest(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<long?> CreateAsync(SqlConnection db, string username)
    {
        var systemId = await db.QuerySingleAsync<long>("SELECT id FROM app.accounts WHERE username = N'system'");
        var parameters = new DynamicParameters()
            .Id("user_id", systemId)
            .Text("username", username, 100)
            .Code("password_hash", "hash", 255)
            .Output("new_user_id", DbType.Int64)
            .Output("problems", DbType.String, -1);
        await db.ExecuteAsync(
            new CommandDefinition(
                "app.accounts_create",
                parameters,
                commandType: CommandType.StoredProcedure,
                cancellationToken: Ct
            )
        );
        return parameters.Get<long?>("new_user_id");
    }

    [Fact]
    public async Task TakenUsernameIsRefusedAsConflict()
    {
        await using var db = new SqlConnection(api.ConnectionString);
        Assert.NotNull(await CreateAsync(db, "taken.username"));

        var e = await Assert.ThrowsAsync<SqlException>(() => CreateAsync(db, "taken.username"));

        Assert.Equal(51901, e.Number);
        Assert.Equal(
            1,
            await db.QuerySingleAsync<int>("SELECT COUNT(*) FROM app.accounts WHERE username = N'taken.username'")
        );
    }
}
