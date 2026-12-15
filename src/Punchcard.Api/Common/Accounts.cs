using Punchcard.Api.Errors;

namespace Punchcard.Api.Common;

/// <summary>The values of app.accounts.status (check ck_accounts_status).</summary>
public static class AccountStatus
{
    public const string Active = "active";
    public const string Blocked = "blocked";
    public static readonly string[] All = [Active, Blocked];
    public const int Length = 20;

    /// <summary>
    /// 51058 for a status that is not one of <see cref="All"/>, before the procedure: a longer text would reach it cut to
    /// <see cref="Length"/> characters.
    /// </summary>
    public static void EnsureKnown(string status)
    {
        if (!All.Contains(status))
            throw new RefusedException([new Problem(51058, "#/status", "A status is active or blocked.")]);
    }
}

/// <summary>The codes of app.account_roles.role (docs/domain.md, Roles); every account has Employee.</summary>
public static class AccountRole
{
    public const string Employee = "employee";
    public const string Manager = "manager";
    public const string Owner = "owner";
    public static readonly string[] All = [Employee, Manager, Owner];
    public const int Length = 20;

    /// <summary>
    /// 51055 for a role that is not one of <see cref="All"/>, before the procedure: a longer text would reach it cut to
    /// <see cref="Length"/> characters.
    /// </summary>
    public static void EnsureKnown(string role)
    {
        if (!All.Contains(role))
            throw new RefusedException([new Problem(51055, "#/role", "A role is employee, manager or owner.")]);
    }
}

/// <summary>
/// The rule of a username (docs/domain-library.md, 51050): 3 to 32 lower-case letters a-z, digits, dot, dash and
/// underscore. A username is kept in lower case, so Ada and ada are the same one; app.accounts_create checks it again.
/// </summary>
public static class Username
{
    public const int MinLength = 3;
    public const int MaxLength = 32;

    /// <summary>The form a username is kept and looked up in.</summary>
    public static string Normalize(string username) => username.ToLowerInvariant();

    /// <summary>The problem of a normalized username, or null when it is fine.</summary>
    public static Problem? Check(string username) =>
        username.Length is >= MinLength and <= MaxLength && username.All(IsAllowed)
            ? null
            : new Problem(
                51050,
                "#/username",
                $"A username has {MinLength} to {MaxLength} characters: lower-case letters, digits, dot, dash and underscore."
            );

    private static bool IsAllowed(char c) => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.' or '-' or '_';
}

/// <summary>Lengths of the columns of app.accounts, for parameters and validation.</summary>
public static class AccountColumns
{
    public const int Username = 100;
    public const int PasswordHash = 255;
}
