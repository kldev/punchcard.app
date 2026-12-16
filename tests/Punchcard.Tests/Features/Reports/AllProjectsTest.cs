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

/// <summary>GET /api/reports/projects: every project of the period with the hours of all people, also zeros.</summary>
[Collection(ApiCollection.Name)]
public sealed class AllProjectsTest(ApiFactory api)
{
    private static readonly DateOnly From = MonthTests.LastMonth;
    private static readonly DateOnly To = MonthTests.LastMonth.AddMonths(1).AddDays(-1);

    private static string Url(bool csv = false) =>
        ApiEndpoints.Reports.Projects + ApiEndpoints.Reports.Period(From, To, csv);

    [Fact]
    public async Task EveryProjectWithTheHoursOfAllPeopleAndThePlan()
    {
        using var ada = await api.PersonAsync();
        using var ben = await api.PersonAsync();
        using var manager = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var planned = ProjectTests.NewCode("P");
        await api.CallAsync(new ProjectCreate(planned, "Planned", From, null, 40 * 60));
        await api.CallAsync(new ProjectStatusChange(planned, ProjectStatus.Active));
        await api.CallAsync(new AssignmentCreate(ada.EmployeeId, planned, From));
        await api.CallAsync(new AssignmentCreate(ben.EmployeeId, planned, From));
        await ada.SaveCellAsync(planned, 8);
        await ben.SaveCellAsync(planned, 2);
        await api.ExecuteSqlAsync(
            "UPDATE app.months SET status = 'approved' WHERE employee_id = @employeeId",
            new { ada.EmployeeId }
        );
        var nobody = ProjectTests.NewCode("Z");
        await api.CallAsync(new ProjectCreate(nobody, "Nobody", From));
        var later = ProjectTests.NewCode("L");
        await api.CallAsync(new ProjectCreate(later, "Later", To.AddDays(1)));

        var report = (await manager.GetFromJsonAsync<AllProjects.Response>(Url(), Ct))!;

        var rows = report.Rows.ToDictionary(r => r.ProjectCode);
        Assert.Equal(
            new AllProjects.Row(planned, "Planned", ProjectStatus.Active, new ReportHours(10, 8, 2), 40, 25),
            rows[planned]
        );
        Assert.Equal(new ReportHours(0, 0, 0), rows[nobody].Hours);
        Assert.Null(rows[nobody].PlannedHours);
        Assert.DoesNotContain(later, rows.Keys);
        Assert.Equal(
            report.Rows.Select(r => r.ProjectCode).Order(StringComparer.Ordinal),
            report.Rows.Select(r => r.ProjectCode)
        );
        Assert.Equal(report.Rows.Sum(r => r.Hours.Hours), report.Total.Hours);
    }

    [Fact]
    public async Task AsACsvFile()
    {
        using var manager = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var code = ProjectTests.NewCode("C");
        await api.CallAsync(new ProjectCreate(code, "Comma, \"quoted\"", From));

        var response = await manager.GetAsync(Url(csv: true), Ct);

        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        var text = Encoding.UTF8.GetString((await response.Content.ReadAsByteArrayAsync(Ct))[3..]);
        Assert.StartsWith(
            "project_code,project_name,status,hours,approved,not_approved,planned_hours,used_percent\r\n",
            text
        );
        Assert.Contains($"\r\n{code},\"Comma, \"\"quoted\"\"\",planned,0,0,0,,\r\n", text);
    }

    [Fact]
    public async Task OnlyAManagerAndAnOwner()
    {
        using var employee = await api.SignedInClientAsync(Ct);

        var response = await employee.GetAsync(Url(), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("51300", await ProjectTests.ProblemsAsync(response));
    }
}
