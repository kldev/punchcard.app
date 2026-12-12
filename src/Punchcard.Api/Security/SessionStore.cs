using System.Buffers.Text;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using Microsoft.Extensions.Options;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Security;

/// <summary>The account of a username, for checking the password.</summary>
public sealed record SignInAccount(long Id, string? PasswordHash, string Status, DateTime? LockedUntil)
{
    public bool CanSignIn(DateTime now) =>
        Status == AccountStatus.Active && (LockedUntil is null || LockedUntil <= now);
}

/// <summary>A valid session: its account and the account's roles as they are now.</summary>
public sealed record ActiveSession(long AccountId, IReadOnlyList<string> Roles);

public interface ISessionStore
{
    Task<SignInAccount?> FindAccountAsync(string username, CancellationToken ct);

    /// <summary>
    /// Counts a wrong password of an account that may sign in; returns the time signing in is locked until when this
    /// attempt locked it, otherwise null.
    /// </summary>
    Task<DateTime?> FailedAsync(long accountId, CancellationToken ct);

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
internal sealed class SessionStore(
    IOptions<DatabaseOptions> database,
    IOptions<SessionLifetimeOptions> options,
    IOptions<SignInLockOptions> signInLock
) : ISessionStore
{
    /// <summary>The longest key accepted; a real one is 43 characters. Longer is not a key and is not hashed.</summary>
    private const int MaxKeyLength = 64;

    public async Task<SignInAccount?> FindAccountAsync(string username, CancellationToken ct)
    {
        await using var connection = database.Value.Connect();
        return await connection.QuerySingleOrDefaultAsync<SignInAccount>(
            new CommandDefinition(
                "SELECT id, password_hash AS PasswordHash, status, locked_until AS LockedUntil FROM app.sign_in_account(@username)",
                new DynamicParameters().Text("username", username, AccountColumns.Username),
                cancellationToken: ct
            )
        );
    }

    public async Task<DateTime?> FailedAsync(long accountId, CancellationToken ct)
    {
        await using var connection = database.Value.Connect();
        var parameters = new DynamicParameters().Id("account_id", accountId);
        parameters.Add("max_attempts", signInLock.Value.MaxFailedAttempts, DbType.Int32);
        parameters.Add("lock_seconds", (int)signInLock.Value.LockDuration.TotalSeconds, DbType.Int32);
        parameters.Add("locked_until", dbType: DbType.DateTime2, direction: ParameterDirection.Output);
        await connection.CallAsync("app.sign_in_failed", parameters, ct);
        return parameters.Get<DateTime?>("locked_until") is { } lockedUntil
            ? DateTime.SpecifyKind(lockedUntil, DateTimeKind.Utc)
            : null;
    }

    public async Task<string> StartAsync(long accountId, CancellationToken ct)
    {
        var key = SessionKeys.NewKey();
        await using var connection = database.Value.Connect();
        await connection.CallAsync(
            "app.session_start",
            new DynamicParameters()
                .Id("account_id", accountId)
                .Bytes("key_hash", SessionKeys.Hash(key), 32)
                .Output("session_id", DbType.Int64),
            ct
        );
        return key;
    }

    public async Task<ActiveSession?> CheckAsync(string key, CancellationToken ct)
    {
        if (key.Length is 0 or > MaxKeyLength)
            return null;

        await using var connection = database.Value.Connect();
        var row = await connection.CallSingleOrDefaultAsync<SessionRow>(
            "app.session_check",
            new DynamicParameters()
                .Bytes("key_hash", SessionKeys.Hash(key), 32)
                .Int("max_age_minutes", (int)options.Value.MaxAge.TotalMinutes)
                .Int("idle_minutes", (int)options.Value.IdleTimeout.TotalMinutes),
            ct
        );
        return row is null ? null : new ActiveSession(row.account_id, row.roles?.Split(',') ?? []);
    }

    // Column names as app.session_check returns them.
    private sealed record SessionRow(long account_id, string? roles);

    public async Task EndAsync(string key, CancellationToken ct)
    {
        if (key.Length is 0 or > MaxKeyLength)
            return;

        await using var connection = database.Value.Connect();
        await connection.CallAsync(
            "app.session_end",
            new DynamicParameters().Bytes("key_hash", SessionKeys.Hash(key), 32),
            ct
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
