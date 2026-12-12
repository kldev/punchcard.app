using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Punchcard.Api.Features.Accounts;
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
/// Creates the accounts listed by app.seed_accounts() that do not exist yet, and the test users, as the system account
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

        foreach (var account in missing)
        {
            var id = await db.CallAsync(AccountsCreate.WithPassword(account.Username, Password(account)!), ct);
            logger.LogInformation("Seed: created {Username} (id {Id})", account.Username, id);
        }
        if (missing.Count == 0)
            logger.LogInformation("Seed: all {Count} seeded accounts exist", accounts.Count);

        if (withTestAccounts && seed.TestUsers > 0)
        {
            var created = await db.CallAsync(
                AccountsCreateTestUsers.WithPassword(seed.TestUsers, seed.TestPassword!),
                ct
            );
            logger.LogInformation(
                "Seed: {Created} of {Count} test users created, the rest existed",
                created,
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
