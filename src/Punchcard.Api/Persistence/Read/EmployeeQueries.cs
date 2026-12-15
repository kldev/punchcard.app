namespace Punchcard.Api.Persistence.Read;

/// <summary>The conditions on app.employee_list that more than one place asks for; each one is translated to SQL.</summary>
public static class EmployeeQueries
{
    public static IQueryable<EmployeeRow> WithId(this IQueryable<EmployeeRow> employees, long id) =>
        employees.Where(e => e.Id == id);

    /// <summary>Part of the name or of the username, any case (the column's collation); none or blank = everybody.</summary>
    public static IQueryable<EmployeeRow> Matching(this IQueryable<EmployeeRow> employees, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return employees;

        var term = search.Trim();
        return employees.Where(e => e.Name.Contains(term) || (e.Username != null && e.Username.Contains(term)));
    }

    /// <summary>Only people who work here today (true), only former ones (false); null = everybody.</summary>
    public static IQueryable<EmployeeRow> Employed(this IQueryable<EmployeeRow> employees, bool? employed) =>
        employed is { } value ? employees.Where(e => e.Employed == value) : employees;
}
