using System.Data;
using Dapper;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Accounts;

/// <summary>app.accounts_create: a new account of an employee who has none; the result is its id.</summary>
public sealed record AccountsCreate(long EmployeeId, string Username, string PasswordHash) : IProcedure<long>
{
    public string Name => "app.accounts_create";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("employee_id", EmployeeId)
            .Text("username", Username, AccountColumns.Username)
            .Code("password_hash", PasswordHash, AccountColumns.PasswordHash)
            .Output("new_user_id", DbType.Int64);

    public long Result(DynamicParameters output) => output.Get<long>("new_user_id");

    /// <summary>Hashes the password here, so nobody passes a plain password where the hash goes.</summary>
    public static AccountsCreate WithPassword(long employeeId, string username, string password) =>
        new(employeeId, username, Passwords.Hash(password));
}

/// <summary>app.account_role_add: gives an account a role; the result is false when it had it already.</summary>
public sealed record AccountRoleAdd(long AccountId, string Role) : IProcedure<bool>
{
    public string Name => "app.account_role_add";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("account_id", AccountId)
            .Code("role", Role, AccountRole.Length)
            .Output("added", DbType.Boolean);

    public bool Result(DynamicParameters output) => output.Get<bool>("added");
}

/// <summary>app.account_role_remove: takes a role; false when the account did not have it.</summary>
public sealed record AccountRoleRemove(long AccountId, string Role) : IProcedure<bool>
{
    public string Name => "app.account_role_remove";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("account_id", AccountId)
            .Code("role", Role, AccountRole.Length)
            .Output("removed", DbType.Boolean);

    public bool Result(DynamicParameters output) => output.Get<bool>("removed");
}

/// <summary>
/// app.accounts_create_test_users: the missing test users user00001..userNNNNN, all with one password hash (hashed once:
/// bcrypt is slow on purpose); the result is how many it created.
/// </summary>
public sealed record AccountsCreateTestUsers(int Count, string PasswordHash) : IProcedure<int>
{
    public string Name => "app.accounts_create_test_users";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Code("password_hash", PasswordHash, AccountColumns.PasswordHash)
            .Int("count", Count)
            .Output("created", DbType.Int32);

    public int Result(DynamicParameters output) => output.Get<int>("created");

    public static AccountsCreateTestUsers WithPassword(int count, string password) =>
        new(count, Passwords.Hash(password));
}

/// <summary>app.account_status_change: blocks or unblocks an account; false when it had that status already.</summary>
public sealed record AccountStatusChange(long AccountId, string Status) : IProcedure<bool>
{
    public string Name => "app.account_status_change";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("account_id", AccountId)
            .Code("status", Status, AccountStatus.Length)
            .Output("changed", DbType.Boolean);

    public bool Result(DynamicParameters output) => output.Get<bool>("changed");
}

/// <summary>app.account_password_reset: a temporary password the person must change at the next sign-in.</summary>
public sealed record AccountPasswordReset(long AccountId, string PasswordHash) : IProcedure<bool>
{
    public string Name => "app.account_password_reset";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("account_id", AccountId)
            .Code("password_hash", PasswordHash, AccountColumns.PasswordHash);

    public bool Result(DynamicParameters output) => true;

    /// <summary>Hashes the password here, so nobody passes a plain password where the hash goes.</summary>
    public static AccountPasswordReset WithPassword(long accountId, string password) =>
        new(accountId, Passwords.Hash(password));
}

/// <summary>
/// app.account_password_change: the signed-in person's new password; ends their other sessions, not
/// <paramref name="SessionId"/>.
/// </summary>
public sealed record AccountPasswordChange(long? SessionId, string PasswordHash) : IProcedure<bool>
{
    public string Name => "app.account_password_change";

    public DynamicParameters Parameters() =>
        new DynamicParameters()
            .Id("session_id", SessionId)
            .Code("password_hash", PasswordHash, AccountColumns.PasswordHash);

    public bool Result(DynamicParameters output) => true;

    public static AccountPasswordChange WithPassword(long? sessionId, string password) =>
        new(sessionId, Passwords.Hash(password));
}
