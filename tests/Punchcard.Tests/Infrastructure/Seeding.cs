using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Seed;

namespace Punchcard.Tests.Infrastructure;

public static class Seeding
{
    /// <summary>The password of the accounts of a seed scenario in the tests.</summary>
    public const string ScenarioPassword = "demo512!";

    /// <summary>The seed with the administrator's test password and, when named, a scenario.</summary>
    public static SeedAccounts Seeder(this ApiFactory api, string? scenario = null) =>
        new(
            api.Services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(
                new SeedOptions
                {
                    Passwords = new(StringComparer.OrdinalIgnoreCase)
                    {
                        ["administrator"] = ApiFactory.AdministratorPassword,
                    },
                    Scenario = scenario,
                    ScenarioPassword = scenario is null ? null : ScenarioPassword,
                }
            ),
            TimeProvider.System,
            NullLoggerFactory.Instance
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
