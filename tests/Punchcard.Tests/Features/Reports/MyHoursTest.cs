using System.Net;
using System.Text;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Reports;
using Punchcard.Tests.Features.Months;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Reports;

/// <summary>GET /api/reports/my-hours: one's own hours by project and week, approved and not yet; as JSON and CSV.</summary>
[Collection(ApiCollection.Name)]
public sealed class MyHoursTest(ApiFactory api)
{
    private static readonly DateOnly From = MonthTests.LastMonth;
    private static readonly DateOnly To = MonthTests.LastMonth.AddMonths(1).AddDays(-1);

    [Fact]
    public async Task OwnHoursByProjectAndWeekWithTheApprovedOnes()
    {
        using var person = await api.PersonAsync();
        using var other = await api.PersonAsync();
        await person.SaveHoursAsync(8, MonthTests.Day);
        await person.SaveHoursAsync(2, MonthTests.Day.AddDays(-7));
        await other.SaveHoursAsync(5, MonthTests.Day);
        await api.ExecuteSqlAsync(
            "UPDATE app.months SET status = 'approved' WHERE employee_id = @employeeId",
            new { person.EmployeeId }
        );
        await person.SaveHoursAsync(1, To.AddDays(1)); // after the period, in a draft month

        var report = (
            await person.Client.GetFromJsonAsync<MyHours.Response>(
                ApiEndpoints.Reports.MyHours + ApiEndpoints.Reports.Period(From, To),
                Ct
            )
        )!;

        Assert.Equal((From, To), (report.From, report.To));
        Assert.Equal(new ReportHours(10, 10, 0), report.Total);
        Assert.Equal(
            [
                (person.Code, CompanyCalendar.WeekOf(MonthTests.Day.AddDays(-7)), 2m),
                (person.Code, CompanyCalendar.WeekOf(MonthTests.Day), 8m),
            ],
            report.Rows.Select(r => (r.ProjectCode, r.Week, r.Hours.Hours))
        );
    }

    [Fact]
    public async Task HoursOfAMonthNotApprovedYetAreCountedApart()
    {
        using var person = await api.PersonAsync();
        await person.SaveHoursAsync(8);
        await person.SendMonthAsync();

        var report = (
            await person.Client.GetFromJsonAsync<MyHours.Response>(
                ApiEndpoints.Reports.MyHours + ApiEndpoints.Reports.Period(From, To),
                Ct
            )
        )!;

        Assert.Equal(new ReportHours(8, 0, 8), report.Total);
    }

    [Fact]
    public async Task AsACsvFile()
    {
        using var person = await api.PersonAsync();
        await person.SaveHoursAsync(7.5m);

        var response = await person.Client.GetAsync(
            ApiEndpoints.Reports.MyHours + ApiEndpoints.Reports.Period(From, To, csv: true),
            Ct
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(
            $"my-hours_{From:yyyy-MM-dd}_{To:yyyy-MM-dd}.csv",
            response.Content.Headers.ContentDisposition?.FileNameStar
                ?? response.Content.Headers.ContentDisposition?.FileName
        );
        var bytes = await response.Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        Assert.Equal(
            "project_code,project_name,week,hours,approved,not_approved\r\n"
                + $"{person.Code},Months,{CompanyCalendar.WeekOf(MonthTests.Day):yyyy-MM-dd},7.5,0,7.5\r\n",
            Encoding.UTF8.GetString(bytes[3..])
        );
    }

    [Theory]
    [InlineData("", "51060#/from 51060#/to")]
    [InlineData("?from=2026-10-10", "51060#/to")]
    [InlineData("?from=2026-10-10&to=2026-10-09", "51060#/to")]
    [InlineData("?from=2026-01-01&to=2027-01-02", "51060#/to")]
    public async Task AWrongPeriodIs400(string query, string problems)
    {
        using var client = await api.SignedInClientAsync(Ct);

        var response = await client.GetAsync(ApiEndpoints.Reports.MyHours + query, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(problems, await ProjectTests.ProblemsAsync(response));
    }

    [Fact]
    public async Task AYearOfDaysIsAPeriodAndAnUnknownFormatIs400()
    {
        using var client = await api.SignedInClientAsync(Ct);

        var year = await client.GetAsync(ApiEndpoints.Reports.MyHours + "?from=2026-01-01&to=2027-01-01", Ct);
        var xml = await client.GetAsync(ApiEndpoints.Reports.MyHours + "?from=2026-01-01&to=2026-01-31&format=xml", Ct);

        Assert.Equal(HttpStatusCode.OK, year.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, xml.StatusCode);
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await api.Client()
            .GetAsync(ApiEndpoints.Reports.MyHours + ApiEndpoints.Reports.Period(From, To), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
