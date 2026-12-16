using System.Net;
using System.Text;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Reports;
using Punchcard.Tests.Features.Months;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Reports;

/// <summary>GET /api/reports/week: people and projects in rows, days in columns; whose rows one may read.</summary>
[Collection(ApiCollection.Name)]
public sealed class WeekHoursTest(ApiFactory api)
{
    private static readonly DateOnly Monday = CompanyCalendar.WeekOf(MonthTests.Day);
    private static readonly DateOnly Sunday = Monday.AddDays(6);

    private static string Url(long? employeeId = null, bool csv = false) =>
        ApiEndpoints.Reports.Week
        + ApiEndpoints.Reports.Period(Monday, Sunday, csv)
        + (employeeId is { } id ? $"&employeeId={id}" : "");

    private static async Task<WeekHours.Response> ReportAsync(HttpClient client, long? employeeId = null) =>
        (await client.GetFromJsonAsync<WeekHours.Response>(Url(employeeId), Ct))!;

    [Fact]
    public async Task APersonAndProjectPerRowWithTheHoursOfEachDay()
    {
        using var ada = await api.PersonAsync();
        using var manager = await api.PersonAsync(AccountRole.Manager);
        await ada.SaveHoursAsync(8, Monday);
        await ada.SaveHoursAsync(6.5m, Monday.AddDays(2));

        var report = await ReportAsync(manager.Client, ada.EmployeeId);

        var row = Assert.Single(report.Rows);
        Assert.Equal((ada.EmployeeId, ada.Code), (row.EmployeeId, row.ProjectCode));
        Assert.Equal([new WeekHours.Day(Monday, 8), new WeekHours.Day(Monday.AddDays(2), 6.5m)], row.Days);
        Assert.Equal(new ReportHours(14.5m, 0, 14.5m), row.Hours);
        Assert.Equal(row.Hours, report.Total);
    }

    [Fact]
    public async Task ASupervisorReadsTheirPeopleOnly()
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.PersonAsync();
        using var ben = await api.PersonAsync();
        await api.SuperviseAsync(ada, boss);
        await ada.SaveHoursAsync(8, Monday);
        await ben.SaveHoursAsync(8, Monday);
        await boss.SaveHoursAsync(8, Monday);

        var report = await ReportAsync(boss.Client);
        var one = await ReportAsync(boss.Client, ada.EmployeeId);
        var other = await boss.Client.GetAsync(Url(ben.EmployeeId), Ct);

        Assert.Equal([ada.EmployeeId], report.Rows.Select(r => r.EmployeeId).Distinct());
        Assert.Equal([ada.EmployeeId], one.Rows.Select(r => r.EmployeeId));
        Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
        Assert.Equal("51301", await ProjectTests.ProblemsAsync(other));
    }

    [Fact]
    public async Task SomebodyWithoutPeopleIs403()
    {
        using var ada = await api.PersonAsync();

        var all = await ada.Client.GetAsync(Url(), Ct);
        var own = await ada.Client.GetAsync(Url(ada.EmployeeId), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, all.StatusCode);
        Assert.Equal("51301", await ProjectTests.ProblemsAsync(all));
        Assert.Equal(HttpStatusCode.Forbidden, own.StatusCode); // their own hours are in My hours
    }

    [Fact]
    public async Task EveryRowOfAPersonCarriesTheStatusOfTheirMonth()
    {
        using var manager = await api.PersonAsync(AccountRole.Manager);
        using var sent = await api.SentAsync();
        using var open = await api.PersonAsync();
        await open.SaveHoursAsync(8, Monday);

        var report = await ReportAsync(manager.Client);

        Assert.Equal(MonthStatus.Submitted, report.Rows.Single(r => r.EmployeeId == sent.EmployeeId).MonthStatus);
        Assert.Equal(MonthStatus.Draft, report.Rows.Single(r => r.EmployeeId == open.EmployeeId).MonthStatus);
    }

    [Fact]
    public async Task APeriodOverTwoMonthsTakesTheMonthOfItsLastDay()
    {
        using var manager = await api.PersonAsync(AccountRole.Manager);
        using var ada = await api.PersonAsync();
        var lastDay = MonthTests.LastMonth.AddMonths(1).AddDays(-1);
        await ada.SaveHoursAsync(8);
        await ada.SaveHoursAsync(4, lastDay);
        await ada.SendMonthAsync(); // last month sent, this month without hours

        var url =
            ApiEndpoints.Reports.Week
            + ApiEndpoints.Reports.Period(lastDay, lastDay.AddDays(1))
            + $"&employeeId={ada.EmployeeId}";
        var report = (await manager.Client.GetFromJsonAsync<WeekHours.Response>(url, Ct))!;

        Assert.Equal(MonthStatus.Draft, Assert.Single(report.Rows).MonthStatus);
    }

    [Fact]
    public async Task AsACsvFileWithAColumnPerDay()
    {
        using var ada = await api.PersonAsync();
        using var owner = await api.PersonAsync(AccountRole.Owner);
        await ada.SaveHoursAsync(7.5m, Monday.AddDays(1));

        var response = await owner.Client.GetAsync(Url(ada.EmployeeId, csv: true), Ct);

        var lines = Encoding.UTF8.GetString((await response.Content.ReadAsByteArrayAsync(Ct))[3..]).Split("\r\n");
        var days = string.Join(',', Enumerable.Range(0, 7).Select(i => Monday.AddDays(i).ToString("yyyy-MM-dd")));
        Assert.Equal(
            $"employee_id,employee_name,project_code,project_name,{days},hours,approved,not_approved,month_status",
            lines[0]
        );
        Assert.EndsWith($",{ada.Code},Months,,7.5,,,,,,7.5,0,7.5,draft", lines[1]);
        Assert.Equal("", lines[2]);
    }
}
