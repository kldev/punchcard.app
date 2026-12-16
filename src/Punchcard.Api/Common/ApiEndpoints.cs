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

        public const string Status = Base + "/accounts/{id:long}/status";

        public static string StatusOf(long id) => $"{Base}/accounts/{id}/status";

        /// <summary>An owner gives the account a temporary password.</summary>
        public const string Password = Base + "/accounts/{id:long}/password";

        public static string PasswordOf(long id) => $"{Base}/accounts/{id}/password";
    }

    public static class Employees
    {
        public const string Create = Base + "/employees";
        public const string List = Base + "/employees";

        /// <summary>Suggestions of a search field: the first <see cref="Suggestions.Top"/> by name.</summary>
        public const string Suggestions = Base + "/employees/suggestions";

        public const string One = Base + "/employees/{id:long}";

        public static string OneOf(long id) => $"{Base}/employees/{id}";

        public const string Name = Base + "/employees/{id:long}/name";

        public static string NameOf(long id) => $"{Base}/employees/{id}/name";

        public const string Employment = Base + "/employees/{id:long}/employment";

        public static string EmploymentOf(long id) => $"{Base}/employees/{id}/employment";

        public const string Supervisor = Base + "/employees/{id:long}/supervisor";

        public static string SupervisorOf(long id) => $"{Base}/employees/{id}/supervisor";
    }

    /// <summary>Projects by their code, such as PRJ-07.</summary>
    public static class Projects
    {
        public const string List = Base + "/projects";
        public const string Create = Base + "/projects";

        public const string One = Base + "/projects/{code}";

        public static string OneOf(string code) => $"{Base}/projects/{Uri.EscapeDataString(code)}";

        public const string Name = Base + "/projects/{code}/name";

        public static string NameOf(string code) => $"{OneOf(code)}/name";

        public const string Dates = Base + "/projects/{code}/dates";

        public static string DatesOf(string code) => $"{OneOf(code)}/dates";

        public const string PlannedHours = Base + "/projects/{code}/planned-hours";

        public static string PlannedHoursOf(string code) => $"{OneOf(code)}/planned-hours";

        public const string Status = Base + "/projects/{code}/status";

        public static string StatusOf(string code) => $"{OneOf(code)}/status";
    }

    public static class Assignments
    {
        public const string List = Base + "/assignments";
        public const string Create = Base + "/assignments";

        public const string One = Base + "/assignments/{id:long}";

        public static string OneOf(long id) => $"{Base}/assignments/{id}";

        public const string Dates = Base + "/assignments/{id:long}/dates";

        public static string DatesOf(long id) => $"{Base}/assignments/{id}/dates";

        /// <summary>The signed-in person's own assignments: the rows of their hours sheet.</summary>
        public const string Mine = Base + "/my/assignments";
    }

    public static class Hours
    {
        /// <summary>The signed-in person's week: any day of it, such as 2026-10-07 for the week from 5 October.</summary>
        public const string Week = Base + "/my/weeks/{day}";

        public static string WeekOf(DateOnly day) => $"{Base}/my/weeks/{day:yyyy-MM-dd}";
    }

    /// <summary>
    /// Months of hours. {month} is any day of the month, such as 2026-10-01 or 2026-10-17 for October 2026, as {day} of a
    /// week is.
    /// </summary>
    public static class Months
    {
        /// <summary>The signed-in person's own months, newest first.</summary>
        public const string MyList = Base + "/my/months";

        /// <summary>The signed-in person's own month.</summary>
        public const string Mine = Base + "/my/months/{month}";

        public static string MineOf(DateOnly month) => $"{Base}/my/months/{month:yyyy-MM-dd}";

        public const string Send = Mine + "/send";

        public static string SendOf(DateOnly month) => $"{MineOf(month)}/send";

        public const string TakeBack = Mine + "/take-back";

        public static string TakeBackOf(DateOnly month) => $"{MineOf(month)}/take-back";

        /// <summary>The sent months waiting for the signed-in person's decision.</summary>
        public const string List = Base + "/months";

        /// <summary>A month of a person, as the one who decides about it reads it.</summary>
        public const string One = Base + "/months/{employeeId:long}/{month}";

        public static string OneOf(long employeeId, DateOnly month) => $"{Base}/months/{employeeId}/{month:yyyy-MM-dd}";

        /// <summary>Several sent months at once.</summary>
        public const string ApproveMany = List + "/approve";

        public const string Approve = One + "/approve";

        public static string ApproveOf(long employeeId, DateOnly month) => $"{OneOf(employeeId, month)}/approve";

        public const string Return = One + "/return";

        public static string ReturnOf(long employeeId, DateOnly month) => $"{OneOf(employeeId, month)}/return";

        public const string Reopen = One + "/reopen";

        public static string ReopenOf(long employeeId, DateOnly month) => $"{OneOf(employeeId, month)}/reopen";

        /// <summary>A comment without an action on a month of a person.</summary>
        public const string Comments = One + "/comments";

        public static string CommentsOf(long employeeId, DateOnly month) => $"{OneOf(employeeId, month)}/comments";

        /// <summary>A comment without an action on one's own month.</summary>
        public const string MyComments = Mine + "/comments";

        public static string MyCommentsOf(DateOnly month) => $"{MineOf(month)}/comments";
    }

    /// <summary>Reports: each takes ?from=&amp;to= (a period) and &amp;format=csv for a file.</summary>
    public static class Reports
    {
        /// <summary>The signed-in person's own hours by project and week.</summary>
        public const string MyHours = Base + "/reports/my-hours";

        /// <summary>Every project with its hours, also zeros.</summary>
        public const string Projects = Base + "/reports/projects";

        /// <summary>One project: in total, by person, by week.</summary>
        public const string Project = Base + "/reports/projects/{code}";

        public static string ProjectOf(string code) => $"{Projects}/{Uri.EscapeDataString(code)}";

        /// <summary>Active and planned projects nobody is on.</summary>
        public const string ProjectsWithoutPeople = Base + "/reports/projects-without-people";

        /// <summary>People and projects by day; &amp;employeeId= for one person.</summary>
        public const string Week = Base + "/reports/week";

        /// <summary>The query string of a period, and of a CSV file when asked.</summary>
        public static string Period(DateOnly from, DateOnly to, bool csv = false) =>
            $"?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}{(csv ? "&format=csv" : "")}";
    }

    /// <summary>The signed-in person's notifications: read, marked read, deleted (one or all).</summary>
    public static class Notifications
    {
        public const string Mine = Base + "/my/notifications";
        public const string Unread = Base + "/my/notifications/unread";
        public const string ReadAll = Base + "/my/notifications/read";
        public const string One = Base + "/my/notifications/{id:long}";
        public const string Read = Base + "/my/notifications/{id:long}/read";

        public static string OneOf(long id) => $"{Base}/my/notifications/{id}";

        public static string ReadOf(long id) => $"{Base}/my/notifications/{id}/read";
    }

    /// <summary>People and accounts together, for the People screen (an owner).</summary>
    public static class People
    {
        public const string List = Base + "/people";
        public const string Summary = Base + "/people/summary";
    }

    /// <summary>The audit, read only: every sign-in attempt and every change of an audited table (an owner).</summary>
    public static class Audit
    {
        public const string SignIns = Base + "/audit/sign-ins";
        public const string Changes = Base + "/audit/changes";
    }

    public static class Auth
    {
        public const string SignIn = Base + "/auth/sign-in";
        public const string SignOut = Base + "/auth/sign-out";
        public const string Me = Base + "/auth/me";

        /// <summary>The signed-in person changes their own password.</summary>
        public const string Password = Base + "/auth/password";

        /// <summary>An owner acts as another account: POST starts, DELETE returns to oneself.</summary>
        public const string ActAs = Base + "/auth/act-as";

        /// <summary>The signed-in person's own open sessions; DELETE one by id signs that browser out.</summary>
        public const string MySessions = Base + "/my/sessions";
        public const string MySession = Base + "/my/sessions/{id:long}";

        public static string MySessionOf(long id) => $"{Base}/my/sessions/{id}";

        /// <summary>The signed-in person's own sign-in attempts.</summary>
        public const string MySignIns = Base + "/my/sign-ins";
    }
}
