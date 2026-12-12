using System.Buffers.Text;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Security;

/// <summary>A valid session: whose it is. Roles come here when the database has them.</summary>
public sealed record ActiveSession(long AccountId, IReadOnlyCollection<string> Roles);

/// <summary>The account of a username, for checking the password.</summary>
public sealed record SignInAccount(long Id, string? PasswordHash, string Status, DateTime? LockedUntil)
{
    public bool CanSignIn(DateTime now) => Status == "active" && (LockedUntil is null || LockedUntil <= now);
}

public interface ISessionStore
{
    Task<SignInAccount?> FindAccountAsync(string username, CancellationToken ct);

    /// <summary>Stores a new session of the account and returns its key, for the cookie.</summary>
    Task<string> StartAsync(long accountId, CancellationToken ct);

    /// <summary>The session of a cookie key, or null when it does not exist, ended, expired, was idle or the account is not active.</summary>
    Task<ActiveSession?> CheckAsync(string key, CancellationToken ct);

    Task EndAsync(string key, CancellationToken ct);
}

/// <summary>
/// Sessions in app.sessions through app.session_*. They run before there is a person, so they go neither through
/// DbSession (it adds @user_id) nor through the read context: the only calls by a key or a username alone.
/// </summary>
internal sealed class SessionStore(IOptions<DatabaseOptions> database, IOptions<SessionLifetimeOptions> options)
    : ISessionStore
{
    /// <summary>The longest key accepted; a real one is 43 characters. Longer is not a key and is not hashed.</summary>
    private const int MaxKeyLength = 64;

    public async Task<SignInAccount?> FindAccountAsync(string username, CancellationToken ct)
    {
        await using var connection = new SqlConnection(database.Value.ConnectionString);
        return await connection.QuerySingleOrDefaultAsync<SignInAccount>(
            new CommandDefinition(
                "SELECT id, password_hash AS PasswordHash, status, locked_until AS LockedUntil FROM app.sign_in_account(@username)",
                new DynamicParameters().Text("username", username, 100),
                cancellationToken: ct
            )
        );
    }

    public async Task<string> StartAsync(long accountId, CancellationToken ct)
    {
        var key = SessionKeys.NewKey();
        await using var connection = new SqlConnection(database.Value.ConnectionString);
        await connection.ExecuteAsync(
            new CommandDefinition(
                "app.session_start",
                new DynamicParameters()
                    .Id("account_id", accountId)
                    .Bytes("key_hash", SessionKeys.Hash(key), 32)
                    .Output("session_id", DbType.Int64),
                commandType: CommandType.StoredProcedure,
                cancellationToken: ct
            )
        );
        return key;
    }

    public async Task<ActiveSession?> CheckAsync(string key, CancellationToken ct)
    {
        if (key.Length is 0 or > MaxKeyLength)
            return null;

        await using var connection = new SqlConnection(database.Value.ConnectionString);
        var accountId = await connection.QuerySingleOrDefaultAsync<long?>(
            new CommandDefinition(
                "app.session_check",
                new DynamicParameters()
                    .Bytes("key_hash", SessionKeys.Hash(key), 32)
                    .Int("max_age_minutes", (int)options.Value.MaxAge.TotalMinutes)
                    .Int("idle_minutes", (int)options.Value.IdleTimeout.TotalMinutes),
                commandType: CommandType.StoredProcedure,
                cancellationToken: ct
            )
        );
        return accountId is { } id ? new ActiveSession(id, []) : null;
    }

    public async Task EndAsync(string key, CancellationToken ct)
    {
        if (key.Length is 0 or > MaxKeyLength)
            return;

        await using var connection = new SqlConnection(database.Value.ConnectionString);
        await connection.ExecuteAsync(
            new CommandDefinition(
                "app.session_end",
                new DynamicParameters().Bytes("key_hash", SessionKeys.Hash(key), 32),
                commandType: CommandType.StoredProcedure,
                cancellationToken: ct
            )
        );
    }
}

public static class SessionKeys
{
    /// <summary>The database keeps only the SHA-256 of a key, so a copy of the database signs nobody in.</summary>
    public static byte[] Hash(string key) => SHA256.HashData(Encoding.ASCII.GetBytes(key));

    /// <summary>A new random key: 32 bytes, base64url, 43 characters.</summary>
    public static string NewKey() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
}
