namespace Punchcard.Api.Common;

public static class ApiEndpoints
{
    public const string Base = "/api";

    public const string Health = "/health";

    public const string Accounts = Base + "/accounts";

    public const string Auth = Base + "/auth";
    public const string SignIn = Auth + "/sign-in";
    public const string SignOut = Auth + "/sign-out";
    public const string Me = Auth + "/me";
}
