using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Tests.Infrastructure;

/// <summary>Accounts and database state for arranging a test, straight in SQL Server.</summary>
public static class TestAccounts
{
    public const string Password = "test-password";

    /// <summary>A username no other test uses: the prefix and random letters, 30 characters.</summary>
    public static string NewUsername(string prefix) => $"{prefix}.{Guid.NewGuid():N}"[..30];

    /// <summary>
    /// app.accounts_create as the system account, with a bcrypt hash of the password. A refusal is not caught: the
    /// SqlException comes out with its number.
    /// </summary>
    public static async Task<long> CreateAccountAsync(
        this ApiFactory api,
        string username,
        CancellationToken ct,
        string password = Password
    )
    {
        await using var db = new SqlConnection(api.ConnectionString);
        var parameters = new DynamicParameters()
            .Id("user_id", await api.SystemAccountIdAsync())
            .Text("username", username, AccountColumns.Username)
            .Code("password_hash", Passwords.Hash(password), AccountColumns.PasswordHash)
            .Output("new_user_id", DbType.Int64)
            .Output("problems", DbType.String, -1);
        await db.CallAsync("app.accounts_create", parameters, ct);
        return parameters.Get<long>("new_user_id");
    }

    public static async Task<long> SystemAccountIdAsync(this ApiFactory api) =>
        await api.QuerySingleAsync<long>("SELECT id FROM app.accounts WHERE username = N'system'");

    public static async Task<T> QuerySingleAsync<T>(this ApiFactory api, string sql, object? parameters = null)
    {
        await using var db = new SqlConnection(api.ConnectionString);
        return await db.QuerySingleAsync<T>(sql, parameters);
    }

    /// <summary>A change no procedure makes yet, such as disabling an account or moving a session back in time.</summary>
    public static async Task ExecuteSqlAsync(this ApiFactory api, string sql, object? parameters = null)
    {
        await using var db = new SqlConnection(api.ConnectionString);
        await db.ExecuteAsync(sql, parameters);
    }
}
