using System.Data;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Punchcard.Api.Common;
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
/// Creates the accounts listed by app.seed_accounts() that do not exist yet, and the test users, as the system account:
/// through DbSession like any request, so in one transaction and in the call log. Runs with
/// <c>dotnet Punchcard.Api.dll --seed</c>; running it again changes nothing.
/// </summary>
public sealed class SeedAccounts(
    IServiceScopeFactory scopes,
    IOptions<SeedOptions> options,
    ILogger<SeedAccounts> logger
)
{
    private const string SystemAccount = "system";

    /// <returns>The process exit code: 0 when every seeded account exists.</returns>
    public async Task<int> RunAsync(CancellationToken ct)
    {
        var seed = options.Value;
        var withTestAccounts = !string.IsNullOrEmpty(seed.TestPassword);

        await using var scope = scopes.CreateAsyncScope();
        var read = scope.ServiceProvider.GetRequiredService<ReadDbContext>();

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

        var systemId = await read
            .Accounts.Where(a => a.Username == SystemAccount)
            .Select(a => (long?)a.Id)
            .SingleOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("There is no system account. Did the migrations run?");
        scope.ServiceProvider.GetRequiredService<CurrentPerson>().SignedIn(systemId, []);

        var db = scope.ServiceProvider.GetRequiredService<DbSession>();
        await db.BeginAsync(ct);

        foreach (var account in missing)
        {
            var created = await db.ExecuteAsync(
                "app.accounts_create",
                new DynamicParameters()
                    .Text("username", account.Username, AccountColumns.Username)
                    .Code("password_hash", Passwords.Hash(Password(account)!), AccountColumns.PasswordHash)
                    .Output("new_user_id", DbType.Int64),
                ct
            );
            logger.LogInformation(
                "Seed: created {Username} (id {Id})",
                account.Username,
                created.Get<long>("new_user_id")
            );
        }
        if (missing.Count == 0)
            logger.LogInformation("Seed: all {Count} seeded accounts exist", accounts.Count);

        if (withTestAccounts && seed.TestUsers > 0)
        {
            // One bcrypt hash for all of them: hashing each one would take minutes.
            var created = await db.ExecuteAsync(
                "app.accounts_create_test_users",
                new DynamicParameters()
                    .Code("password_hash", Passwords.Hash(seed.TestPassword!), AccountColumns.PasswordHash)
                    .Int("count", seed.TestUsers)
                    .Output("created", DbType.Int32),
                ct
            );
            logger.LogInformation(
                "Seed: {Created} of {Count} test users created, the rest existed",
                created.Get<int>("created"),
                seed.TestUsers
            );
        }

        await db.CommitAsync(ct);
        return 0;
    }

    /// <summary>The account's own password; a test account without one takes the shared test password.</summary>
    private string? Password(SeedAccountRow account) =>
        options.Value.Passwords.GetValueOrDefault(account.Username) is { Length: > 0 } own ? own
        : account.Kind == SeedKinds.Test && !string.IsNullOrEmpty(options.Value.TestPassword)
            ? options.Value.TestPassword
        : null;
}
