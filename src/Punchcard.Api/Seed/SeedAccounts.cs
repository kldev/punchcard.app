using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Features.Employees;
using Punchcard.Api.Persistence;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;
using Punchcard.Api.Seed.Scenarios;

namespace Punchcard.Api.Seed;

public sealed class SeedOptions
{
    /// <summary>Password of each seeded account by username, e.g. Seed__Passwords__administrator.</summary>
    public Dictionary<string, string> Passwords { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The demo data to create after the seeded accounts (Seed__Scenario), by its name, such as software-house
    /// (<see cref="SeedScenarios"/>); none = no demo data (production).
    /// </summary>
    public string? Scenario { get; init; }

    /// <summary>One password of every account of the scenario (Seed__ScenarioPassword); needed with a scenario.</summary>
    public string? ScenarioPassword { get; init; }
}

/// <summary>
/// Creates the accounts listed by app.seed_accounts() that do not exist yet and gives the roles of
/// app.seed_account_roles() they miss, as the system account (<see cref="SystemAccount.RunAsync{T}"/>); then, when
/// Seed__Scenario names one, the demo data of that scenario. Runs with <c>dotnet Punchcard.Api.dll --seed</c>; running
/// it again changes nothing.
/// </summary>
public sealed class SeedAccounts(
    IServiceScopeFactory scopes,
    IOptions<SeedOptions> options,
    TimeProvider time,
    ILoggerFactory loggers
)
{
    private readonly ILogger logger = loggers.CreateLogger<SeedAccounts>();

    /// <returns>The process exit code: 0 when every seeded account exists and the scenario, if any, is there.</returns>
    public async Task<int> RunAsync(CancellationToken ct)
    {
        var seed = options.Value;
        ISeedScenario? scenario = null;
        if (!string.IsNullOrEmpty(seed.Scenario))
        {
            scenario = SeedScenarios.Find(seed.Scenario, time, loggers);
            if (scenario is null)
            {
                logger.LogError(
                    "Seed: no scenario {Scenario}; there are {Scenarios}",
                    seed.Scenario,
                    string.Join(", ", SeedScenarios.Names)
                );
                return 1;
            }
            if (string.IsNullOrEmpty(seed.ScenarioPassword))
            {
                logger.LogError("Seed: set Seed__ScenarioPassword, the password of the accounts of the scenario");
                return 1;
            }
        }

        var exit = await scopes.RunAsync((db, read) => SeedAsync(db, read, ct), ct);
        return exit != 0 || scenario is null ? exit : await scenario.RunAsync(scopes, seed.ScenarioPassword!, ct);
    }

    private async Task<int> SeedAsync(DbSession db, ReadDbContext read, CancellationToken ct)
    {
        var accounts = await read.SeedAccounts().OrderBy(a => a.Username).ToListAsync(ct);
        // Read before any write: the accounts created below are in an uncommitted transaction.
        var roles = await read.SeedAccountRoles().Where(r => !r.HasRole).ToListAsync(ct);
        var missing = accounts.Where(a => a.Existing < a.Expected).ToList();

        var noPassword = missing.Where(a => Password(a) is null).Select(a => a.Username).ToList();
        if (noPassword.Count > 0)
        {
            foreach (var username in noPassword)
                logger.LogError(
                    "Seed: no password for {Username}; set Seed__Passwords__{Username}",
                    username,
                    username
                );
            return 1;
        }

        var created = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var account in missing)
        {
            // Every account belongs to an employee: the person first, then their account.
            var employeeId = await db.CallAsync(new EmployeeCreate(account.Name, account.EmployedFrom), ct);
            var id = await db.CallAsync(
                AccountsCreate.WithPassword(employeeId, account.Username, Password(account)!),
                ct
            );
            created[account.Username] = id;
            logger.LogInformation("Seed: created {Username} (id {Id})", account.Username, id);
        }
        if (missing.Count == 0)
            logger.LogInformation("Seed: all {Count} seeded accounts exist", accounts.Count);

        foreach (var role in roles)
        {
            if ((role.AccountId ?? created.GetValueOrDefault(role.Username)) is not (> 0 and var accountId))
                continue;
            await db.CallAsync(new AccountRoleAdd(accountId, role.Role), ct);
            logger.LogInformation("Seed: {Username} is {Role}", role.Username, role.Role);
        }

        return 0;
    }

    private string? Password(SeedAccountRow account) =>
        options.Value.Passwords.GetValueOrDefault(account.Username) is { Length: > 0 } own ? own : null;
}
