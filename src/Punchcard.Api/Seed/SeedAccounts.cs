using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Seed;

public sealed class SeedOptions
{
    /// <summary>Password of each seeded account by username, e.g. Seed__Passwords__administrator.</summary>
    public Dictionary<string, string> Passwords { get; init; } = [];

    /// <summary>
    /// One password of every test account (Seed__TestPassword): the test employees and the test users. Without it no
    /// test account is created.
    /// </summary>
    public string? TestPassword { get; init; }

    /// <summary>How many test users user00001..userNNNNN to create (Seed__TestUsers); 0 = none.</summary>
    public int TestUsers { get; init; } = 10000;
}

/// <summary>Kinds of seeded accounts, as seed_accounts() returns them.</summary>
public static class SeedKinds
{
    public const string Required = "required";
    public const string Test = "test";
}

/// <summary>A row of seed_accounts(): a seeded account, how many there should be and how many there are.</summary>
public sealed record SeedAccount(string Username, string Kind, int Expected, int Existing);

/// <summary>
/// Creates the accounts listed by seed_accounts() that do not exist yet, as the system user, in one transaction.
/// Runs with <c>dotnet Punchcard.Api.dll --seed</c>; running it again changes nothing.
/// </summary>
public sealed class SeedAccounts(
    IOptions<DatabaseOptions> database,
    IOptions<SeedOptions> seed,
    ILogger<SeedAccounts> logger
)
{
    /// <returns>The process exit code: 0 when every seeded account exists.</returns>
    public async Task<int> RunAsync(CancellationToken ct)
    {
        await using var connection = new SqlConnection(database.Value.ConnectionString);
        await connection.OpenAsync(ct);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(ct);

        var accounts = await ReadAsync(connection, transaction, ct);
        var missing = accounts.Where(a => a.Existing < a.Expected).ToList();

        var skipped = missing
            .Where(a => a.Kind == SeedKinds.Test && string.IsNullOrEmpty(seed.Value.TestPassword))
            .ToList();
        if (skipped.Count > 0)
        {
            logger.LogInformation(
                "Seed: {Count} test accounts skipped; set Seed__TestPassword to create them",
                skipped.Count
            );
            missing = missing.Except(skipped).ToList();
        }

        var noPassword = missing.Where(a => string.IsNullOrEmpty(Password(a))).ToList();
        if (noPassword.Count > 0)
        {
            foreach (var account in noPassword)
                logger.LogError(
                    "Seed: no password for {Username}; set Seed__Passwords__{Username}",
                    account.Username,
                    account.Username
                );
            return 1;
        }

        var systemUserId = await SystemUserAsync(connection, transaction, ct);
        foreach (var account in missing)
        {
            var id = await CreateAsync(connection, transaction, systemUserId, account, ct);
            logger.LogInformation("Seed: created {Username} (id {Id})", account.Username, id);
        }
        if (missing.Count == 0)
            logger.LogInformation("Seed: all {Count} seeded accounts exist", accounts.Count);

        if (!string.IsNullOrEmpty(seed.Value.TestPassword) && seed.Value.TestUsers > 0)
        {
            var created = await CreateTestUsersAsync(connection, transaction, systemUserId, ct);
            logger.LogInformation(
                "Seed: {Created} of {Count} test users created, the rest existed",
                created,
                seed.Value.TestUsers
            );
        }

        await transaction.CommitAsync(ct);
        return 0;
    }

    public static async Task<List<SeedAccount>> ReadAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        CancellationToken ct
    ) =>
        (
            await connection.QueryAsync<SeedAccount>(
                new CommandDefinition(
                    "SELECT username, kind, expected, existing FROM app.seed_accounts() ORDER BY username",
                    transaction: transaction,
                    cancellationToken: ct
                )
            )
        ).ToList();

    /// <summary>The account's own password; a test employee without one takes the shared test password.</summary>
    private string? Password(SeedAccount account) =>
        seed.Value.Passwords.FirstOrDefault(p =>
            string.Equals(p.Key, account.Username, StringComparison.OrdinalIgnoreCase)
        ).Value
        ?? (account.Kind == SeedKinds.Test ? seed.Value.TestPassword : null);

    private static async Task<long> SystemUserAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        CancellationToken ct
    )
    {
        var parameters = new DynamicParameters().Output("user_id", DbType.Int64);
        await connection.ExecuteAsync(
            new CommandDefinition(
                "app.get_system_user",
                parameters,
                transaction,
                commandType: CommandType.StoredProcedure,
                cancellationToken: ct
            )
        );
        return parameters.Get<long?>("user_id")
            ?? throw new InvalidOperationException("There is no system account. Did the migrations run?");
    }

    private async Task<long> CreateAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        long systemUserId,
        SeedAccount account,
        CancellationToken ct
    )
    {
        var parameters = new DynamicParameters()
            .Id("user_id", systemUserId)
            .Text("username", account.Username, 100)
            .Code("password_hash", Passwords.Hash(Password(account)!), 255)
            .Output("new_user_id", DbType.Int64)
            .Output("problems", DbType.String, -1);

        await connection.ExecuteAsync(
            new CommandDefinition(
                "app.accounts_create",
                parameters,
                transaction,
                commandType: CommandType.StoredProcedure,
                cancellationToken: ct
            )
        );

        if (parameters.Get<string?>("problems") is { } json)
            throw DbErrors.FromJson(json);

        return parameters.Get<long>("new_user_id");
    }

    /// <summary>user00001..userNNNNN, one bcrypt hash of the test password for all: hashing each one would take minutes.</summary>
    private async Task<int> CreateTestUsersAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        long systemUserId,
        CancellationToken ct
    )
    {
        var parameters = new DynamicParameters()
            .Id("user_id", systemUserId)
            .Code("password_hash", Passwords.Hash(seed.Value.TestPassword!), 255)
            .Int("count", seed.Value.TestUsers)
            .Output("created", DbType.Int32);

        await connection.ExecuteAsync(
            new CommandDefinition(
                "app.accounts_create_test_users",
                parameters,
                transaction,
                commandType: CommandType.StoredProcedure,
                commandTimeout: 300,
                cancellationToken: ct
            )
        );
        return parameters.Get<int>("created");
    }
}
