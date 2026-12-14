using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Features.Employees;
using Punchcard.Api.Security;

namespace Punchcard.Tests.Infrastructure;

/// <summary>Accounts and database state for arranging a test, straight in SQL Server.</summary>
public static class TestAccounts
{
    public const string Password = "test-password";

    /// <summary>A username no other test uses: the prefix and random letters, 30 characters.</summary>
    public static string NewUsername(string prefix) => $"{prefix}.{Guid.NewGuid():N}"[..30];

    /// <summary>The first day of employment of the employees tests create.</summary>
    public static readonly DateOnly EmployedFrom = new(2026, 1, 1);

    /// <summary>app.employee_create through DbSession as the system account: an employee without an account.</summary>
    public static Task<long> CreateEmployeeAsync(this ApiFactory api, string name, CancellationToken ct) =>
        api
            .Services.GetRequiredService<IServiceScopeFactory>()
            .RunAsync((db, _) => db.CallAsync(new EmployeeCreate(name, EmployedFrom), ct), ct);

    /// <summary>
    /// app.accounts_create through DbSession as the system account, as the seed does: an employee named after the
    /// username, then their account. A refusal comes out as the RefusedException the API turns into its answer.
    /// </summary>
    public static async Task<long> CreateAccountAsync(
        this ApiFactory api,
        string username,
        CancellationToken ct,
        string password = Password
    )
    {
        var employeeId = await api.CreateEmployeeAsync(username, ct);
        return await api.CreateAccountForAsync(employeeId, username, ct, password);
    }

    /// <summary>app.accounts_create for an employee that exists.</summary>
    public static Task<long> CreateAccountForAsync(
        this ApiFactory api,
        long employeeId,
        string username,
        CancellationToken ct,
        string password = Password
    ) =>
        api
            .Services.GetRequiredService<IServiceScopeFactory>()
            .RunAsync((db, _) => db.CallAsync(AccountsCreate.WithPassword(employeeId, username, password), ct), ct);

    /// <summary>app.account_role_add through DbSession as the system account.</summary>
    public static Task<bool> AddRoleAsync(this ApiFactory api, long accountId, string role, CancellationToken ct) =>
        api
            .Services.GetRequiredService<IServiceScopeFactory>()
            .RunAsync((db, _) => db.CallAsync(new AccountRoleAdd(accountId, role), ct), ct);

    /// <summary>The role codes of an account, sorted.</summary>
    public static async Task<string[]> RolesAsync(this ApiFactory api, string username)
    {
        await using var db = new SqlConnection(api.ConnectionString);
        return (
            await db.QueryAsync<string>(
                """
                SELECT r.role FROM app.account_roles AS r JOIN app.accounts AS a ON a.id = r.account_id
                WHERE a.username = @username ORDER BY r.role
                """,
                new { username }
            )
        ).ToArray();
    }

    public static async Task<long> SystemAccountIdAsync(this ApiFactory api) =>
        await api.QuerySingleAsync<long>(
            "SELECT id FROM app.accounts WHERE username = @username",
            new { username = SystemAccount.Username }
        );

    public static async Task<T> QuerySingleAsync<T>(this ApiFactory api, string sql, object? parameters = null)
    {
        await using var db = new SqlConnection(api.ConnectionString);
        return await db.QuerySingleAsync<T>(sql, parameters);
    }

    /// <summary>A change no procedure makes yet, such as disabling an account or moving a session back in time.</summary>
    public static async Task<T[]> QueryAsync<T>(this ApiFactory api, string sql, object? parameters = null)
    {
        await using var db = new SqlConnection(api.ConnectionString);
        return [.. await db.QueryAsync<T>(sql, parameters)];
    }

    public static async Task ExecuteSqlAsync(this ApiFactory api, string sql, object? parameters = null)
    {
        await using var db = new SqlConnection(api.ConnectionString);
        await db.ExecuteAsync(sql, parameters);
    }
}
