using System.Buffers.Text;
using System.Data;
using System.Diagnostics;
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
    /// <summary>Why the account cannot sign in now whatever the password, or null when it can.</summary>
    public string? Refusal(DateTime now) =>
        PasswordHash is null || Status != AccountStatus.Active ? SignInResult.NotActive
        : LockedUntil > now ? SignInResult.Locked
        : null;
}

/// <summary>The result of a sign-in attempt in audit.sign_in_log.</summary>
public static class SignInResult
{
    public const string SignedIn = "signed_in";
    public const string WrongPassword = "wrong_password";
    public const string Locked = "locked";
    public const string NotActive = "not_active";
    public const string UnknownUser = "unknown_user";

    /// <summary>The results an account's history can have (unknown_user has no account).</summary>
    public static readonly string[] OfAccount = [SignedIn, WrongPassword, Locked, NotActive];

    /// <summary>Every result, as the check constraint of audit.sign_in_log lists them.</summary>
    public static readonly string[] All = [SignedIn, WrongPassword, Locked, NotActive, UnknownUser];
}

/// <summary>One sign-in attempt for audit.sign_in_log: never the password, never the typed username.</summary>
public sealed record SignInAttempt(
    long? AccountId,
    string Result,
    string? IpAddress,
    string? UserAgent,
    long? SessionId = null,
    DateTime? LockedUntil = null
);

/// <summary>A started session: its id and the key for the cookie.</summary>
public sealed record StartedSession(long Id, string Key);

/// <summary>
/// A valid session: its account, the account's roles as they are now, its id, whether the account must change its
/// password first, and the owner who acts as the account in this session (null: nobody).
/// </summary>
public sealed record ActiveSession(
    long AccountId,
    IReadOnlyList<string> Roles,
    long SessionId,
    bool MustChangePassword,
    long? ActedBy = null
);

public interface ISessionStore
{
    Task<SignInAccount?> FindAccountAsync(string username, CancellationToken ct);

    /// <summary>
    /// Counts a wrong password of an account that may sign in; returns the time signing in is locked until when this
    /// attempt locked it, otherwise null.
    /// </summary>
    Task<DateTime?> FailedAsync(long accountId, CancellationToken ct);

    /// <summary>Stores a new session of the account and returns it with its key, for the cookie.</summary>
    Task<StartedSession> StartAsync(long accountId, CancellationToken ct);

    /// <summary>Writes a sign-in attempt into audit.sign_in_log.</summary>
    Task RecordAsync(SignInAttempt attempt, CancellationToken ct);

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
                new DynamicParameters().Text("username", Username.Normalize(username), AccountColumns.Username),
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

    public async Task<StartedSession> StartAsync(long accountId, CancellationToken ct)
    {
        var key = SessionKeys.NewKey();
        await using var connection = database.Value.Connect();
        var parameters = new DynamicParameters()
            .Id("account_id", accountId)
            .Bytes("key_hash", SessionKeys.Hash(key), 32)
            .Output("session_id", DbType.Int64);
        await connection.CallAsync("app.session_start", parameters, ct);
        return new StartedSession(parameters.Get<long>("session_id"), key);
    }

    public async Task RecordAsync(SignInAttempt attempt, CancellationToken ct)
    {
        var parameters = new DynamicParameters()
            .Id("account_id", attempt.AccountId)
            .Code("result", attempt.Result, 20)
            .Id("session_id", attempt.SessionId)
            .Code("ip_address", attempt.IpAddress, 45)
            // A longer user agent is cut: it is for a person to recognise the browser.
            .Text("user_agent", attempt.UserAgent?[..Math.Min(attempt.UserAgent.Length, 200)], 200)
            .Code("trace_id", Activity.Current?.TraceId.ToString(), 55);
        parameters.Add("locked_until", attempt.LockedUntil, DbType.DateTime2);

        await using var connection = database.Value.Connect();
        await connection.CallAsync("audit.sign_in_log_add", parameters, ct);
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
        return row is null
            ? null
            : new ActiveSession(
                row.account_id,
                row.roles?.Split(',') ?? [],
                row.session_id,
                row.must_change_password,
                row.acted_by
            );
    }

    // Column names as app.session_check returns them.
    private sealed record SessionRow(
        long account_id,
        string? roles,
        long session_id,
        bool must_change_password,
        long? acted_by
    );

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
