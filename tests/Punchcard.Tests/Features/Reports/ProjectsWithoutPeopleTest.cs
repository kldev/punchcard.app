using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Assignments;
using Punchcard.Api.Features.Projects;
using Punchcard.Api.Features.Reports;
using Punchcard.Tests.Features.Months;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Reports;

/// <summary>GET /api/reports/projects-without-people: active and planned projects nobody is on in the period.</summary>
[Collection(ApiCollection.Name)]
public sealed class ProjectsWithoutPeopleTest(ApiFactory api)
{
    private static readonly DateOnly From = MonthTests.LastMonth;
    private static readonly DateOnly To = MonthTests.LastMonth.AddMonths(1).AddDays(-1);

    private static string Url(bool csv = false) =>
        ApiEndpoints.Reports.ProjectsWithoutPeople + ApiEndpoints.Reports.Period(From, To, csv);

    private async Task<string> ProjectAsync(string status, DateOnly startsOn)
    {
        var code = ProjectTests.NewCode("W");
        await api.CallAsync(new ProjectCreate(code, "Without " + code, startsOn));
        if (status != ProjectStatus.Planned)
            await api.CallAsync(new ProjectStatusChange(code, ProjectStatus.Active));
        if (status == ProjectStatus.OnHold)
            await api.CallAsync(new ProjectStatusChange(code, ProjectStatus.OnHold));
        return code;
    }

    [Fact]
    public async Task ActiveFirstThenPlannedWithSinceWhenAndTheLastPerson()
    {
        using var ada = await api.PersonAsync();
        using var manager = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var start = From.AddMonths(-2);
        var left = await ProjectAsync(ProjectStatus.Active, start);
        var assignment = await api.CallAsync(new AssignmentCreate(ada.EmployeeId, left, start));
        await api.CallAsync(new AssignmentDatesChange(assignment, start, From.AddDays(-10)));
        var never = await ProjectAsync(ProjectStatus.Active, start.AddDays(1));
        var planned = await ProjectAsync(ProjectStatus.Planned, start);
        var onHold = await ProjectAsync(ProjectStatus.OnHold, start);
        var withAda = await ProjectAsync(ProjectStatus.Active, start);
        await api.CallAsync(new AssignmentCreate(ada.EmployeeId, withAda, start));
        var later = await ProjectAsync(ProjectStatus.Planned, To.AddDays(1));

        var report = (await manager.GetFromJsonAsync<ProjectsWithoutPeople.Response>(Url(), Ct))!;

        var codes = new[] { left, never, planned, onHold, withAda, later };
        var name = await api.QuerySingleAsync<string>(
            "SELECT name FROM app.employees WHERE id = @employeeId",
            new { ada.EmployeeId }
        );
        Assert.Equal(
            [
                new ProjectsWithoutPeople.Row(
                    never,
                    "Without " + never,
                    ProjectStatus.Active,
                    start.AddDays(1),
                    null,
                    null
                ),
                new ProjectsWithoutPeople.Row(
                    left,
                    "Without " + left,
                    ProjectStatus.Active,
                    From.AddDays(-9),
                    ada.EmployeeId,
                    name
                ),
                new ProjectsWithoutPeople.Row(planned, "Without " + planned, ProjectStatus.Planned, start, null, null),
            ],
            report.Rows.Where(r => codes.Contains(r.ProjectCode))
        );
        Assert.Equal(
            report.Rows.OrderBy(r => r.Status == ProjectStatus.Active ? 0 : 1).ThenBy(r => r.WithoutPeopleSince),
            report.Rows,
            (a, b) => a.Status == b.Status && a.WithoutPeopleSince == b.WithoutPeopleSince
        );
    }

    [Fact]
    public async Task AsACsvFileAndOnlyForAManagerAndAnOwner()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        using var employee = await api.SignedInClientAsync(Ct);

        var csv = await owner.GetAsync(Url(csv: true), Ct);
        var forbidden = await employee.GetAsync(Url(), Ct);

        Assert.Equal("text/csv", csv.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith(
            "project_code,project_name,status,without_people_since,last_employee_id,last_employee_name\r\n",
            System.Text.Encoding.UTF8.GetString((await csv.Content.ReadAsByteArrayAsync(Ct))[3..])
        );
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal("51300", await ProjectTests.ProblemsAsync(forbidden));
    }
}
