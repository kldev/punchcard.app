namespace Punchcard.Api.Common;

/// <summary>
/// What a person may do, from their roles (docs/domain-library.md, Capability). Endpoints check a capability, not a
/// role, and GET /api/auth/me lists them, so the page builds its menu from the same list. Reading and deciding about
/// the hours of one's own people is not a capability: it depends on who reports to whom.
/// </summary>
public static class Capability
{
    public const string RecordOwnHours = "record_own_hours";
    public const string ReadAllHours = "read_all_hours";
    public const string ReadPeople = "read_people";
    public const string ManageProjects = "manage_projects";
    public const string ManageAssignments = "manage_assignments";
    public const string OpenProjectReports = "open_project_reports";
    public const string ManagePeople = "manage_people";
    public const string ManageAccounts = "manage_accounts";
    public const string ActAsEmployee = "act_as_employee";
    public const string DecideWithoutSupervisor = "decide_without_supervisor";
    public const string ReopenMonth = "reopen_month";

    /// <summary>Each capability with the roles that give it, in the order of the domain library.</summary>
    private static readonly (string Code, string[] Roles)[] Table =
    [
        (RecordOwnHours, [AccountRole.Employee, AccountRole.Manager, AccountRole.Owner]),
        (ReadAllHours, [AccountRole.Manager, AccountRole.Owner]),
        (ReadPeople, [AccountRole.Manager, AccountRole.Owner]),
        (ManageProjects, [AccountRole.Manager, AccountRole.Owner]),
        (ManageAssignments, [AccountRole.Manager, AccountRole.Owner]),
        (OpenProjectReports, [AccountRole.Manager, AccountRole.Owner]),
        (ManagePeople, [AccountRole.Owner]),
        (ManageAccounts, [AccountRole.Owner]),
        (ActAsEmployee, [AccountRole.Owner]),
        (DecideWithoutSupervisor, [AccountRole.Owner]),
        (ReopenMonth, [AccountRole.Owner]),
    ];

    public static IReadOnlyList<string> All => [.. Table.Select(c => c.Code)];

    /// <summary>The capabilities the roles give.</summary>
    public static IReadOnlyList<string> Of(IEnumerable<string> roles)
    {
        var set = roles.ToHashSet(StringComparer.Ordinal);
        return [.. Table.Where(c => c.Roles.Any(set.Contains)).Select(c => c.Code)];
    }

    extension(ICurrentPerson person)
    {
        /// <summary>The signed-in person's roles give the capability.</summary>
        public bool Can(string capability) => Of(person.Roles).Contains(capability);
    }
}
