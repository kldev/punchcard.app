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

        /// <summary>One role of one account: PUT gives it, DELETE takes it.</summary>
        public const string Role = Base + "/accounts/{id:long}/roles/{role}";

        public static string RoleOf(long id, string role) => $"{Base}/accounts/{id}/roles/{Uri.EscapeDataString(role)}";

        public const string SignIns = Base + "/accounts/{id:long}/sign-ins";

        public static string SignInsOf(long id) => $"{Base}/accounts/{id}/sign-ins";
    }

    public static class Employees
    {
        public const string Create = Base + "/employees";
    }

    public static class Auth
    {
        public const string SignIn = Base + "/auth/sign-in";
        public const string SignOut = Base + "/auth/sign-out";
        public const string Me = Base + "/auth/me";
    }
}
