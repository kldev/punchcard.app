using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Features.Reports;
using Punchcard.Api.Seed.Scenarios;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Seed;

/// <summary>
/// The seed scenario software-house: a whole company through the procedures. Tests share the database, so its people
/// are found as those on its internal project INT-01, and other tests' rows are left out.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class SoftwareHouseTest(ApiFactory api) : IAsyncLifetime
{
    private const string People = """
        SELECT DISTINCT a.employee_id FROM app.assignments AS a
        JOIN app.projects AS p ON p.id = a.project_id
        WHERE p.code = 'INT-01'
        """;

    public async ValueTask InitializeAsync()
    {
        Assert.Equal(0, await api.Seeder(SoftwareHouse.ScenarioName).RunAsync(Ct));
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task RunningItAgainChangesNothing()
    {
        var before = await api.QuerySingleAsync<(int, int)>(
            "SELECT (SELECT COUNT(*) FROM app.employees), (SELECT COUNT(*) FROM app.hours_entries)"
        );

        Assert.Equal(0, await api.Seeder(SoftwareHouse.ScenarioName).RunAsync(Ct));

        Assert.Equal(
            before,
            await api.QuerySingleAsync<(int, int)>(
                "SELECT (SELECT COUNT(*) FROM app.employees), (SELECT COUNT(*) FROM app.hours_entries)"
            )
        );
    }

    [Fact]
    public async Task TheCompanyHasItsPeopleProjectsAndStatuses()
    {
        Assert.Equal(23, (await api.QueryAsync<long>(People)).Count());
        Assert.Equal(
            [
                ("INT-01", "active"),
                ("PRJ-01", "active"),
                ("PRJ-02", "active"),
                ("PRJ-03", "active"),
                ("PRJ-04", "active"),
                ("PRJ-05", "active"),
                ("PRJ-06", "closed"),
                ("PRJ-07", "on_hold"),
                ("PRJ-08", "planned"),
                ("PRJ-09", "active"),
                ("PRJ-10", "active"),
            ],
            await api.QueryAsync<(string, string)>(
                "SELECT code, status FROM app.projects WHERE code = 'INT-01' OR code LIKE 'PRJ-[01][0-9]' ORDER BY code"
            )
        );
        Assert.Equal(
            ["employee", "employee", "manager", "owner"],
            await api.QueryAsync<string>(
                $"""
                SELECT r.role FROM app.account_roles AS r JOIN app.accounts AS a ON a.id = r.account_id
                WHERE a.employee_id IN ({People}) AND (r.role <> 'employee' OR a.status = 'blocked' OR a.must_change_password = 1)
                ORDER BY r.role
                """
            )
        );
    }

    [Fact]
    public async Task HoursAreRecordedByEachPersonAndMonthsGoThroughEveryStatus()
    {
        // Nobody records hours for another person: every entry is changed by the person's own account.
        Assert.Equal(
            0,
            await api.QuerySingleAsync<int>(
                $"""
                SELECT COUNT(*) FROM app.hours_entries AS h JOIN app.accounts AS a ON a.employee_id = h.employee_id
                WHERE h.employee_id IN ({People}) AND h.changed_by <> a.id
                """
            )
        );
        Assert.Equal(
            1,
            await api.QuerySingleAsync<int>(
                $"""
                SELECT COUNT(*) FROM (SELECT employee_id, day FROM app.hours_entries WHERE employee_id IN ({People})
                GROUP BY employee_id, day HAVING SUM(minutes) > 12 * 60) AS long_days
                """
            )
        );

        var lastMonth = CompanyCalendar.MonthOf(DateOnly.FromDateTime(DateTime.Today)).AddMonths(-1);
        Assert.Equal(
            ["approved", "draft", "returned", "submitted"],
            await api.QueryAsync<string>(
                $"SELECT DISTINCT status FROM app.months WHERE employee_id IN ({People}) AND month = @lastMonth ORDER BY status",
                new { lastMonth }
            )
        );
        Assert.Equal(
            ["approve", "reopen", "return", "send", "take_back"],
            await api.QueryAsync<string>(
                $"""
                SELECT DISTINCT c.action FROM app.month_comments AS c JOIN app.months AS m ON m.id = c.month_id
                WHERE m.employee_id IN ({People}) ORDER BY c.action
                """
            )
        );
    }

    [Fact]
    public async Task ItsPeopleSignInWithTheScenarioPassword()
    {
        var accounts = await api.QueryAsync<(string Username, string Status, bool MustChange, bool Owner)>(
            $"""
            SELECT a.username, a.status, a.must_change_password,
                CAST(IIF(EXISTS (SELECT 1 FROM app.account_roles AS r WHERE r.account_id = a.id AND r.role = 'owner'), 1, 0) AS bit)
            FROM app.accounts AS a WHERE a.employee_id IN ({People})
            """
        );
        var owner = accounts.Single(a => a.Owner);
        var newcomer = accounts.Single(a => a.MustChange);
        var leaver = accounts.Single(a => a.Status == AccountStatus.Blocked);

        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(owner.Username)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(newcomer.Username)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(leaver.Username)).StatusCode);
        Assert.All(accounts, a => Assert.Matches("^[a-z0-9.-]{3,32}$", a.Username));
    }

    [Fact]
    public async Task ReportsHaveSomethingToShow()
    {
        using var manager = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var period = ApiEndpoints.Reports.Period(CompanyCalendar.MonthOf(today).AddMonths(-1), today);

        var report = (
            await manager.GetFromJsonAsync<ProjectsWithoutPeople.Response>(
                ApiEndpoints.Reports.ProjectsWithoutPeople + period,
                Ct
            )
        )!;

        var rows = report.Rows.Where(r => r.ProjectCode is "PRJ-09" or "PRJ-10").ToList();
        Assert.Equal(["PRJ-09", "PRJ-10"], rows.Select(r => r.ProjectCode).Order());
        Assert.NotNull(rows.Single(r => r.ProjectCode == "PRJ-09").LastEmployeeName);
        Assert.Null(rows.Single(r => r.ProjectCode == "PRJ-10").LastEmployeeName);
    }

    private async Task<HttpResponseMessage> SignInAsync(string username)
    {
        using var client = api.Client();
        return await client.PostAsJsonAsync(
            ApiEndpoints.Auth.SignIn,
            new SignIn.Request(username, Seeding.ScenarioPassword),
            Ct
        );
    }
}
