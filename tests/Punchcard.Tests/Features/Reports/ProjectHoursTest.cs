using System.Net;
using System.Text;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Assignments;
using Punchcard.Api.Features.Projects;
using Punchcard.Api.Features.Reports;
using Punchcard.Tests.Features.Months;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Reports;

/// <summary>GET /api/reports/projects/{code}: a project's hours in total, by person, by week.</summary>
[Collection(ApiCollection.Name)]
public sealed class ProjectHoursTest(ApiFactory api)
{
    private static readonly DateOnly From = MonthTests.LastMonth;
    private static readonly DateOnly To = MonthTests.LastMonth.AddMonths(1).AddDays(-1);

    private static string Url(string code, bool csv = false) =>
        ApiEndpoints.Reports.ProjectOf(code) + ApiEndpoints.Reports.Period(From, To, csv);

    /// <summary>A new active project of 100 planned hours with Ada and Ben on it.</summary>
    private async Task<string> ProjectAsync(params Person[] people)
    {
        var code = ProjectTests.NewCode("R");
        await api.CallAsync(new ProjectCreate(code, "Report", From, null, 100 * 60));
        await api.CallAsync(new ProjectStatusChange(code, ProjectStatus.Active));
        foreach (var person in people)
            await api.CallAsync(new AssignmentCreate(person.EmployeeId, code, From));
        return code;
    }

    [Fact]
    public async Task TheHoursOfAllPeopleByPersonAndWeek()
    {
        using var ada = await api.PersonAsync();
        using var ben = await api.PersonAsync();
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var code = await ProjectAsync(ada, ben);
        var week1 = MonthTests.Day.AddDays(-7);
        await ada.SaveCellAsync(code, 8, week1);
        await ada.SaveCellAsync(code, 4);
        await ben.SaveCellAsync(code, 3);
        await ben.SaveCellAsync(ben.Code, 5); // another project
        await api.ExecuteSqlAsync(
            "UPDATE app.months SET status = 'approved' WHERE employee_id = @employeeId",
            new { ada.EmployeeId }
        );

        var report = (await owner.GetFromJsonAsync<ProjectHours.Response>(Url(code), Ct))!;

        Assert.Equal(
            (code, "Report", 100m, 15m),
            (report.ProjectCode, report.ProjectName, report.PlannedHours!.Value, report.UsedPercent!.Value)
        );
        Assert.Equal(new ReportHours(15, 12, 3), report.Total);
        Assert.Equal(
            [(ada.EmployeeId, 12m), (ben.EmployeeId, 3m)],
            report.People.Select(p => (p.EmployeeId, p.Hours.Hours)).OrderBy(p => p.EmployeeId)
        );
        Assert.Equal(
            [(CompanyCalendar.WeekOf(week1), 8m), (CompanyCalendar.WeekOf(MonthTests.Day), 7m)],
            report.Weeks.Select(w => (w.Monday, w.Hours.Hours))
        );
        Assert.Equal(3, report.Rows.Count);
        Assert.Equal(report.Total.Hours, report.Rows.Sum(r => r.Hours.Hours));
    }

    [Fact]
    public async Task AProjectWithoutHoursHasZeros()
    {
        using var manager = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var code = await ProjectAsync();

        var report = (await manager.GetFromJsonAsync<ProjectHours.Response>(Url(code), Ct))!;

        Assert.Equal((new ReportHours(0, 0, 0), 0m), (report.Total, report.UsedPercent!.Value));
        Assert.Empty(report.People);
        Assert.Empty(report.Weeks);
    }

    [Fact]
    public async Task AsACsvFile()
    {
        using var ada = await api.PersonAsync();
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var code = await ProjectAsync(ada);
        await ada.SaveCellAsync(code, 2.25m);

        var response = await owner.GetAsync(Url(code, csv: true), Ct);

        Assert.Equal(
            $"project-{code}_{From:yyyy-MM-dd}_{To:yyyy-MM-dd}.csv",
            response.Content.Headers.ContentDisposition?.FileNameStar
                ?? response.Content.Headers.ContentDisposition?.FileName
        );
        var name = await api.QuerySingleAsync<string>(
            "SELECT name FROM app.employees WHERE id = @employeeId",
            new { ada.EmployeeId }
        );
        Assert.Equal(
            "employee_id,employee_name,week,hours,approved,not_approved\r\n"
                + $"{ada.EmployeeId},{name},{CompanyCalendar.WeekOf(MonthTests.Day):yyyy-MM-dd},2.25,0,2.25\r\n",
            Encoding.UTF8.GetString((await response.Content.ReadAsByteArrayAsync(Ct))[3..])
        );
    }

    [Fact]
    public async Task OnlyAManagerAndAnOwnerAndAProjectThatExists()
    {
        using var employee = await api.SignedInClientAsync(Ct);
        using var manager = await api.SignedInClientAsync(Ct, AccountRole.Manager);

        var forbidden = await employee.GetAsync(Url("PRJ-01"), Ct);
        var missing = await manager.GetAsync(Url(ProjectTests.NewCode("X")), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal("51300", await ProjectTests.ProblemsAsync(forbidden));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("51401", await ProjectTests.ProblemsAsync(missing));
    }
}
