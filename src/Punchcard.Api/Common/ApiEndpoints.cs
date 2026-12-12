namespace Punchcard.Api.Common;

/// <summary>Every route of the API as a constant: the endpoints map them and the tests call them.</summary>
public static class ApiEndpoints
{
    public const string Base = "/api";

    public const string Health = "/health";

    public static class Accounts
    {
        public const string List = Base + "/accounts";
        public const string Create = Base + "/accounts";
    }

    public static class Auth
    {
        public const string SignIn = Base + "/auth/sign-in";
        public const string SignOut = Base + "/auth/sign-out";
        public const string Me = Base + "/auth/me";
    }
}
