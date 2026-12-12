using Dapper;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Punchcard.Api.Persistence;
using Punchcard.Api.Seed;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Seed;

[Collection(ApiCollection.Name)]
public sealed class SeedAccountsTest(ApiFactory api)
{
    private const string TestPassword = "Employee@Password";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private SeedAccounts Seeder(string? testPassword) =>
        new(
            api.Services.GetRequiredService<IOptions<DatabaseOptions>>(),
            Options.Create(
                new SeedOptions
                {
                    Passwords = new() { ["administrator"] = ApiFactory.AdministratorPassword },
                    TestPassword = testPassword,
                }
            ),
            NullLogger<SeedAccounts>.Instance
        );

    [Fact]
    public async Task SeedCreatesAdministratorAlwaysAndTestEmployeesOnlyWithTestPassword()
    {
        await using var db = new SqlConnection(api.ConnectionString);

        // Production: no test password, only the administrator.
        Assert.Equal(0, await Seeder(testPassword: null).RunAsync(Ct));
        var accounts = await SeedAccounts.ReadAsync(db, null, Ct);
        Assert.All(accounts, a => Assert.Equal(a.Kind == SeedKinds.Required ? 1 : 0, a.Existing));
        Assert.Contains(accounts, a => a.Kind == SeedKinds.Test);

        // Local: with the test password the test employees come too; a second run changes nothing.
        Assert.Equal(0, await Seeder(TestPassword).RunAsync(Ct));
        Assert.Equal(0, await Seeder(TestPassword).RunAsync(Ct));
        accounts = await SeedAccounts.ReadAsync(db, null, Ct);
        Assert.All(accounts, a => Assert.Equal(a.Expected, a.Existing));

        var systemId = await db.QuerySingleAsync<long>("SELECT id FROM accounts WHERE username = N'system'");
        foreach (var account in accounts)
        {
            var (hash, changedBy) = await db.QuerySingleAsync<(string, long)>(
                "SELECT password_hash, changed_by FROM accounts WHERE username = @username",
                new { username = account.Username }
            );
            var password = account.Kind == SeedKinds.Test ? TestPassword : ApiFactory.AdministratorPassword;
            Assert.Equal(
                PasswordVerificationResult.Success,
                new PasswordHasher<object>().VerifyHashedPassword(new object(), hash, password)
            );
            Assert.Equal(systemId, changedBy);
        }
    }
}
