using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Seed;

namespace Punchcard.Tests.Infrastructure;

public static class Seeding
{
    /// <summary>The seed with the administrator's test password and, when given, the test password and test users.</summary>
    public static SeedAccounts Seeder(this ApiFactory api, string? testPassword, int testUsers) =>
        new(
            api.Services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(
                new SeedOptions
                {
                    Passwords = new(StringComparer.OrdinalIgnoreCase)
                    {
                        ["administrator"] = ApiFactory.AdministratorPassword,
                    },
                    TestPassword = testPassword,
                    TestUsers = testUsers,
                }
            ),
            NullLogger<SeedAccounts>.Instance
        );

    /// <summary>What app.seed_accounts() says now.</summary>
    public static async Task<List<SeedAccountRow>> SeedAccountsAsync(this ApiFactory api, CancellationToken ct)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return await scope
            .ServiceProvider.GetRequiredService<ReadDbContext>()
            .SeedAccounts()
            .OrderBy(a => a.Username)
            .ToListAsync(ct);
    }
}
