using Dapper;
using Microsoft.Data.SqlClient;
using Punchcard.Api.Security;
using Punchcard.Api.Seed;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Seed;

[Collection(ApiCollection.Name)]
public sealed class SeedAccountsTest(ApiFactory api)
{
    private const string TestPassword = "user512!";
    private const int TestUsers = 5;

    [Fact]
    public async Task SeedCreatesAdministratorAlwaysAndTestAccountsOnlyWithTestPassword()
    {
        await using var db = new SqlConnection(api.ConnectionString);

        // Production: no test password, only the administrator.
        Assert.Equal(0, await api.Seeder(testPassword: null, TestUsers).RunAsync(Ct));
        var accounts = await api.SeedAccountsAsync(Ct);
        Assert.All(accounts, a => Assert.Equal(a.Kind == SeedKinds.Required ? 1 : 0, a.Existing));
        Assert.Contains(accounts, a => a.Kind == SeedKinds.Test);
        Assert.Equal(0, await TestUsersAsync(db));
        Assert.Equal(["employee", "owner"], await api.RolesAsync("administrator"));

        // Local: with the test password the test employees come too; a second run changes nothing.
        Assert.Equal(0, await api.Seeder(TestPassword, TestUsers).RunAsync(Ct));
        var roleRows = await RoleRowsAsync(db);
        Assert.Equal(0, await api.Seeder(TestPassword, TestUsers).RunAsync(Ct));
        Assert.Equal(roleRows, await RoleRowsAsync(db));
        accounts = await api.SeedAccountsAsync(Ct);
        Assert.All(accounts, a => Assert.Equal(a.Expected, a.Existing));

        // Test users: user00001..user00005, one hash for all; the second run created none.
        Assert.Equal(TestUsers, await TestUsersAsync(db));
        var hashes = (
            await db.QueryAsync<string>(
                "SELECT DISTINCT password_hash FROM app.accounts WHERE username LIKE N'user[0-9][0-9][0-9][0-9][0-9]'"
            )
        ).ToList();
        Assert.True(Passwords.Verify(TestPassword, Assert.Single(hashes)));

        // Roles: employee for every seeded account and test user, owner and manager from app.seed_account_roles().
        Assert.Equal(["employee", "manager"], await api.RolesAsync("anna.nowak"));
        Assert.Equal(["employee"], await api.RolesAsync("jan.kowalski"));
        Assert.Equal(["employee"], await api.RolesAsync("user00005"));
        Assert.Empty(await api.RolesAsync("system"));

        var systemId = await api.SystemAccountIdAsync();
        foreach (var account in accounts)
        {
            var (hash, changedBy) = await db.QuerySingleAsync<(string, long)>(
                "SELECT password_hash, changed_by FROM app.accounts WHERE username = @username",
                new { username = account.Username }
            );
            var password = account.Kind == SeedKinds.Test ? TestPassword : ApiFactory.AdministratorPassword;
            Assert.StartsWith("$2", hash); // bcrypt
            Assert.True(Passwords.Verify(password, hash));
            Assert.Equal(systemId, changedBy);
        }
    }

    private static Task<int> RoleRowsAsync(SqlConnection db) =>
        db.QuerySingleAsync<int>("SELECT COUNT(*) FROM app.account_roles");

    private static Task<int> TestUsersAsync(SqlConnection db) =>
        db.QuerySingleAsync<int>(
            "SELECT COUNT(*) FROM app.accounts WHERE username LIKE N'user[0-9][0-9][0-9][0-9][0-9]'"
        );
}
