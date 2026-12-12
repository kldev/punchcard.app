namespace Punchcard.Api.Common;

/// <summary>The values of app.accounts.status (check ck_accounts_status).</summary>
public static class AccountStatus
{
    public const string Active = "active";
    public const string Disabled = "disabled";
    public static readonly string[] All = [Active, Disabled];
}

/// <summary>Lengths of the columns of app.accounts, for parameters and validation.</summary>
public static class AccountColumns
{
    public const int Username = 100;
    public const int PasswordHash = 255;
}
