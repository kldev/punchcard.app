using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Features.Employees;
using Punchcard.Api.Persistence;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Security;

namespace Punchcard.Api.Seed;

public sealed class SeedOptions
{
    /// <summary>Password of each seeded account by username, e.g. Seed__Passwords__administrator.</summary>
    public Dictionary<string, string> Passwords { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// One password of every test account (Seed__TestPassword): the test employees and the test users. Without it no
    /// test account is created.
    /// </summary>
    public string? TestPassword { get; init; }

    /// <summary>How many test users user00001..userNNNNN to create (Seed__TestUsers); 0 = none.</summary>
    public int TestUsers { get; init; } = 10000;
}

/// <summary>Kinds of seeded accounts, as app.seed_accounts() returns them.</summary>
public static class SeedKinds
{
    public const string Required = "required";
    public const string Test = "test";
}

/// <summary>
/// Creates the accounts listed by app.seed_accounts() that do not exist yet, gives the roles of app.seed_account_roles()
/// they miss, and creates the test users, as the system account
/// (<see cref="SystemAccount.RunAsync{T}"/>). Runs with
/// <c>dotnet Punchcard.Api.dll --seed</c>; running it again changes nothing.
/// </summary>
public sealed class SeedAccounts(
    IServiceScopeFactory scopes,
    IOptions<SeedOptions> options,
    ILogger<SeedAccounts> logger
)
{
    /// <returns>The process exit code: 0 when every seeded account exists.</returns>
    public Task<int> RunAsync(CancellationToken ct) => scopes.RunAsync((db, read) => SeedAsync(db, read, ct), ct);

    private async Task<int> SeedAsync(DbSession db, ReadDbContext read, CancellationToken ct)
    {
        var seed = options.Value;
        var withTestAccounts = !string.IsNullOrEmpty(seed.TestPassword);

        var accounts = await read.SeedAccounts().OrderBy(a => a.Username).ToListAsync(ct);
        // Read before any write: the accounts created below are in an uncommitted transaction.
        var roles = await read.SeedAccountRoles().Where(r => !r.HasRole).ToListAsync(ct);
        var missing = accounts.Where(a => a.Existing < a.Expected).ToList();
        if (!withTestAccounts && missing.RemoveAll(a => a.Kind == SeedKinds.Test) is > 0 and var skipped)
            logger.LogInformation(
                "Seed: {Count} test accounts skipped; set Seed__TestPassword to create them",
                skipped
            );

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

        // A role of an account that was skipped (a test account without the test password) waits for it.
        foreach (var role in roles)
        {
            if ((role.AccountId ?? created.GetValueOrDefault(role.Username)) is not (> 0 and var accountId))
                continue;
            await db.CallAsync(new AccountRoleAdd(accountId, role.Role), ct);
            logger.LogInformation("Seed: {Username} is {Role}", role.Username, role.Role);
        }

        if (withTestAccounts && seed.TestUsers > 0)
        {
            var testUsers = await db.CallAsync(
                AccountsCreateTestUsers.WithPassword(seed.TestUsers, seed.TestPassword!),
                ct
            );
            logger.LogInformation(
                "Seed: {Created} of {Count} test users created, the rest existed",
                testUsers,
                seed.TestUsers
            );
        }

        return 0;
    }

    /// <summary>The account's own password; a test account without one takes the shared test password.</summary>
    private string? Password(SeedAccountRow account) =>
        options.Value.Passwords.GetValueOrDefault(account.Username) is { Length: > 0 } own ? own
        : account.Kind == SeedKinds.Test && !string.IsNullOrEmpty(options.Value.TestPassword)
            ? options.Value.TestPassword
        : null;
}
