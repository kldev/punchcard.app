namespace Punchcard.Api.Persistence.Read;

/// <summary>The conditions on app.assignment_list that more than one place asks for; each one is translated to SQL.</summary>
public static class AssignmentQueries
{
    /// <summary>Assignments that cover the day (both days count; no last day is open); null = all.</summary>
    public static IQueryable<AssignmentRow> On(this IQueryable<AssignmentRow> assignments, DateOnly? day) =>
        day is { } d ? assignments.Where(a => a.From <= d && (a.To == null || a.To >= d)) : assignments;

    /// <summary>By project and first day, then id: a stable order, so no row moves between slices.</summary>
    public static IOrderedQueryable<AssignmentRow> InOrder(this IQueryable<AssignmentRow> assignments) =>
        assignments.OrderBy(a => a.ProjectCode).ThenBy(a => a.From).ThenBy(a => a.Id);
}
