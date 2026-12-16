using Punchcard.Api.Errors;

namespace Punchcard.Api.Common;

/// <summary>
/// The company's calendar (docs/domain.md, Assumptions): one time zone, Poland with summer time, weeks from Monday to
/// Sunday. The same day as app.company_today in the database.
/// </summary>
public static class CompanyCalendar
{
    private static readonly TimeZoneInfo Poland = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");

    public static DateOnly Today(TimeProvider time) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), Poland).DateTime);

    /// <summary>The moment the day starts in the company, in UTC, as the database keeps times.</summary>
    public static DateTime StartUtc(DateOnly day) =>
        TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), Poland);

    /// <summary>The Monday of the week of the day.</summary>
    public static DateOnly WeekOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>The first day of the month of the day.</summary>
    public static DateOnly MonthOf(DateOnly day) => new(day.Year, day.Month, 1);
}

/// <summary>
/// Hours of a cell (docs/domain.md, Hours entry): the API speaks hours, such as 7.5; the database keeps whole minutes,
/// from 0 to 24 hours in steps of 15 minutes (51001); 0 clears the cell.
/// </summary>
public static class CellHours
{
    public const int MaxNote = 500;

    /// <summary>
    /// A day of all projects above this is long: the supervisor sees a mark (docs/domain.md, rule 4); the same 12 hours as
    /// app.month_list.long_days.
    /// </summary>
    public const int LongDayMinutes = 12 * 60;

    /// <summary>The minutes of the hours, or null when they are below 0, above 24 or not whole quarters of an hour.</summary>
    public static int? ToMinutes(decimal hours)
    {
        var minutes = hours * 60;
        return minutes is >= 0 and <= 1440 && minutes % 15 == 0 ? (int)minutes : null;
    }

    public static decimal FromMinutes(int minutes) => minutes / 60m;

    public static Problem Invalid(string pointer) =>
        new(51001, pointer, "Hours are from 0 to 24, in steps of 15 minutes.");
}
