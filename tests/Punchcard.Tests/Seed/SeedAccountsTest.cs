using Dapper;
using Microsoft.Data.SqlClient;
using Punchcard.Api.Security;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Seed;

[Collection(ApiCollection.Name)]
public sealed class SeedAccountsTest(ApiFactory api)
{
    [Fact]
    public async Task SeedCreatesTheAdministratorOnceAsTheSystemAccount()
    {
        await using var db = new SqlConnection(api.ConnectionString);

        Assert.Equal(0, await api.Seeder().RunAsync(Ct));
        var roleRows = await RoleRowsAsync(db);
        Assert.Equal(0, await api.Seeder().RunAsync(Ct));

        Assert.Equal(roleRows, await RoleRowsAsync(db));
        var account = Assert.Single(await api.SeedAccountsAsync(Ct));
        Assert.Equal(("administrator", 1, 1), (account.Username, account.Expected, account.Existing));
        Assert.Equal(["employee", "owner"], await api.RolesAsync("administrator"));
        Assert.Empty(await api.RolesAsync("system"));

        var (id, hash, changedBy) = await db.QuerySingleAsync<(long, string, long)>(
            "SELECT id, password_hash, changed_by FROM app.accounts WHERE username = N'administrator'"
        );
        Assert.StartsWith("$2", hash); // bcrypt
        Assert.True(Passwords.Verify(ApiFactory.AdministratorPassword, hash));
        // Created by system; a sign-in (another test) writes the account itself as the last to change it.
        Assert.Contains(changedBy, new[] { await api.SystemAccountIdAsync(), id });
    }

    [Fact]
    public async Task AnUnknownScenarioIsAnError()
    {
        Assert.Equal(1, await api.Seeder("no-such-scenario").RunAsync(Ct));
    }

    private static Task<int> RoleRowsAsync(SqlConnection db) =>
        db.QuerySingleAsync<int>("SELECT COUNT(*) FROM app.account_roles");
}
