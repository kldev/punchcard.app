using Punchcard.Api.Errors;

namespace Punchcard.Api.Common;

/// <summary>The codes of app.projects.status (check ck_projects_status) and their flow (docs/domain-library.md).</summary>
public static class ProjectStatus
{
    public const string Planned = "planned";
    public const string Active = "active";
    public const string OnHold = "on_hold";
    public const string Closed = "closed";
    public static readonly string[] All = [Planned, Active, OnHold, Closed];
    public const int Length = 20;

    /// <summary>
    /// 51028 for a status that is not one of <see cref="All"/>, before the procedure: a longer text would reach it cut to
    /// <see cref="Length"/> characters.
    /// </summary>
    public static void EnsureKnown(string status)
    {
        if (!All.Contains(status))
            throw new RefusedException([
                new Problem(51028, "#/status", "A project status is planned, active, on_hold or closed."),
            ]);
    }
}

/// <summary>
/// The code of a project, such as PRJ-07 (docs/domain-library.md, 51020): 2 to 20 upper-case letters, digits or dashes,
/// starting with a letter. Typed in any case, kept in upper case; app.project_create checks it again.
/// </summary>
public static class ProjectCode
{
    public const int MinLength = 2;
    public const int MaxLength = 20;

    public static string Normalize(string code) => code.Trim().ToUpperInvariant();

    /// <summary>The problem of a normalized code, or null when it is fine.</summary>
    public static Problem? Check(string code) =>
        code.Length is >= MinLength and <= MaxLength
        && code[0] is >= 'A' and <= 'Z'
        && code.All(c => c is (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '-')
            ? null
            : new Problem(
                51020,
                "#/code",
                "A code is 2 to 20 upper-case letters, digits or dashes, and starts with a letter."
            );

    /// <summary>
    /// The normalized code of a route. A code no project can have is 404 (51401) here: a longer one would reach the
    /// procedure cut to <see cref="MaxLength"/> characters and could name another project.
    /// </summary>
    public static string OfRoute(string code)
    {
        var normalized = Normalize(code);
        return Check(normalized) is null
            ? normalized
            : throw new RefusedException([new Problem(51401, null, "The project does not exist.")]);
    }
}

/// <summary>
/// Planned hours (docs/domain.md, Project): the API speaks hours, such as 600 or 7.5; the database keeps whole minutes in
/// steps of 15 (51023).
/// </summary>
public static class PlannedHours
{
    /// <summary>The minutes of the hours, or a problem when they are not above 0 or not whole quarters of an hour.</summary>
    public static (int? Minutes, Problem? Problem) ToMinutes(decimal? hours)
    {
        if (hours is null)
            return (null, null);

        var minutes = hours.Value * 60;
        return minutes > 0 && minutes % 15 == 0 && minutes <= int.MaxValue
            ? ((int)minutes, null)
            : (null, new Problem(51023, "#/plannedHours", "Planned hours are more than 0, in steps of 15 minutes."));
    }

    public static decimal? FromMinutes(int? minutes) => minutes is null ? null : minutes.Value / 60m;
}

/// <summary>Lengths of the columns of app.projects, for parameters and validation.</summary>
public static class ProjectColumns
{
    public const int Code = ProjectCode.MaxLength;
    public const int Name = 100;
}
