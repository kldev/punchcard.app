namespace Punchcard.Api.Common;

/// <summary>The values of app.accounts.status (check ck_accounts_status).</summary>
public static class AccountStatus
{
    public const string Active = "active";
    public const string Disabled = "disabled";
    public static readonly string[] All = [Active, Disabled];
}

/// <summary>The codes of app.account_roles.role (docs/domain.md, Roles); every account has Employee.</summary>
public static class AccountRole
{
    public const string Employee = "employee";
    public const string Manager = "manager";
    public const string Owner = "owner";
    public static readonly string[] All = [Employee, Manager, Owner];
    public const int Length = 20;
}

/// <summary>Lengths of the columns of app.accounts, for parameters and validation.</summary>
public static class AccountColumns
{
    public const int Username = 100;
    public const int PasswordHash = 255;
}
