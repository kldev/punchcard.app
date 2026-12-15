using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Features.Assignments;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Features.Hours;
using Punchcard.Api.Features.Projects;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Hours;

/// <summary>
/// GET and PUT /api/my/weeks/{day} over HTTP, and app.hours_week_save straight: a person records their own week, all
/// or none; a repeat writes nothing; a cell changed elsewhere is not overwritten; every rule points at its cell.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class SaveWeekTest(ApiFactory api)
{
    /// <summary>Last week, Monday: every day of it is past, whenever the tests run.</summary>
    private static readonly DateOnly Monday = CompanyCalendar
        .WeekOf(CompanyCalendar.Today(TimeProvider.System))
        .AddDays(-7);

    private sealed record Person(HttpClient Client, long AccountId, long EmployeeId, string Code) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }

    private Task<T> CallAsync<T>(IProcedure<T> procedure) =>
        api.Services.GetRequiredService<IServiceScopeFactory>().RunAsync((db, _) => db.CallAsync(procedure, Ct), Ct);

    /// <summary>An active project started a month before the week.</summary>
    private async Task<string> ActiveProjectAsync()
    {
        var code = ProjectTests.NewCode("H");
        await CallAsync(new ProjectCreate(code, "Hours", Monday.AddDays(-30)));
        await CallAsync(new ProjectStatusChange(code, ProjectStatus.Active));
        return code;
    }

    /// <summary>A signed-in person with no role but employee, assigned to a new active project for good.</summary>
    private async Task<Person> PersonAsync()
    {
        var username = TestAccounts.NewUsername("hours");
        var accountId = await api.CreateAccountAsync(username, Ct);
        var employeeId = await api.QuerySingleAsync<long>(
            "SELECT employee_id FROM app.accounts WHERE id = @accountId",
            new { accountId }
        );
        var code = await ActiveProjectAsync();
        await CallAsync(new AssignmentCreate(employeeId, code, Monday.AddDays(-30)));

        var client = api.Client();
        (
            await client.PostAsJsonAsync(
                ApiEndpoints.Auth.SignIn,
                new SignIn.Request(username, TestAccounts.Password),
                Ct
            )
        ).EnsureSuccessStatusCode();
        return new Person(client, accountId, employeeId, code);
    }

    private static SaveWeek.CellInput Cell(
        string code,
        int day,
        decimal hours,
        string? note = null,
        byte[]? rowVersion = null
    ) => new(code, Monday.AddDays(day), hours, note, rowVersion);

    private static Task<HttpResponseMessage> SaveAsync(HttpClient client, params SaveWeek.CellInput[] cells) =>
        client.PutAsJsonAsync(ApiEndpoints.Hours.WeekOf(Monday.AddDays(3)), new SaveWeek.Request(cells), Ct);

    private static async Task<SaveWeek.Response> SavedAsync(HttpClient client, params SaveWeek.CellInput[] cells)
    {
        var response = await SaveAsync(client, cells);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SaveWeek.Response>(Ct))!;
    }

    private static async Task<GetWeek.Response> WeekAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<GetWeek.Response>(ApiEndpoints.Hours.WeekOf(Monday), Ct))!;

    private Task<int> WritesAsync(long employeeId) =>
        api.QuerySingleAsync<int>(
            """
            SELECT COUNT(*) FROM audit.change_log
            WHERE table_name = 'app.hours_entries' AND JSON_VALUE(COALESCE(new_row, old_row), '$.employee_id') = @employeeId
            """,
            new { employeeId = employeeId.ToString() }
        );

    /// <summary>app.hours_week_save as the person, past the API: its problems, or null when it saved.</summary>
    private Task<string?> ProcedureAsync(long accountId, object[] cells) =>
        api.QuerySingleAsync<string?>(
            """
            DECLARE @problems nvarchar(max);
            EXEC app.hours_week_save @user_id = @accountId, @week = @week, @cells = @cells, @problems = @problems OUTPUT;
            SELECT @problems;
            """,
            new
            {
                accountId,
                week = Monday.ToDateTime(TimeOnly.MinValue),
                cells = JsonSerializer.Serialize(cells, JsonSerializerOptions.Web),
            }
        );

    private static string Numbers(string? problems) =>
        problems is null
            ? ""
            : string.Join(
                " ",
                JsonDocument
                    .Parse(problems)
                    .RootElement.EnumerateArray()
                    .Select(p => $"{p.GetProperty("number").GetInt32()}{p.GetProperty("pointer").GetString()}")
            );

    [Fact]
    public async Task SavedReadChangedAndClearedAndARepeatWritesNothing()
    {
        using var person = await PersonAsync();

        var saved = await SavedAsync(
            person.Client,
            Cell(person.Code.ToLowerInvariant(), 0, 8),
            Cell(person.Code, 1, 7.5m, "  Review  ")
        );

        Assert.Equal(Monday, saved.Week);
        Assert.Equal(
            [(Monday, 8m, (string?)null), (Monday.AddDays(1), 7.5m, "Review")],
            saved.Cells.Select(c => (c.Day, c.Hours, c.Note))
        );
        Assert.Equal(15.5m, saved.Total);
        Assert.Equal([8m, 7.5m, 0, 0, 0, 0, 0], saved.Days.Select(d => d.Hours));

        var week = await WeekAsync(person.Client);
        var row = Assert.Single(week.Rows);
        Assert.Equal((person.Code, ProjectStatus.Active, 15.5m), (row.ProjectCode, row.ProjectStatus, row.Total));
        Assert.Equal([new GetWeek.Assigned(Monday.AddDays(-30), null)], row.Assigned);
        Assert.Equal(15.5m, week.Total);
        Assert.All(week.Months, m => Assert.Equal("draft", m.Status));
        Assert.Equal(2, await WritesAsync(person.EmployeeId));

        // The page sends the same numbers again, with no row versions at all: nothing to write, nothing in the way.
        await SavedAsync(person.Client, Cell(person.Code, 0, 8), Cell(person.Code, 1, 7.5m, "Review"));
        Assert.Equal(2, await WritesAsync(person.EmployeeId));

        var monday = week.Rows[0].Cells[0];
        var tuesday = week.Rows[0].Cells[1];
        var changed = await SavedAsync(
            person.Client,
            Cell(person.Code, 0, 6, rowVersion: monday.RowVersion),
            Cell(person.Code, 1, 0, rowVersion: tuesday.RowVersion)
        );

        var only = Assert.Single(changed.Cells);
        Assert.Equal((Monday, 6m), (only.Day, only.Hours));
        Assert.NotEqual(monday.RowVersion, only.RowVersion);
        Assert.Equal(4, await WritesAsync(person.EmployeeId));
        Assert.Equal(
            0,
            await api.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM app.hours_entries WHERE employee_id = @id AND minutes = 0",
                new { id = person.EmployeeId }
            )
        );
    }

    [Fact]
    public async Task ACellChangedElsewhereIsNotOverwritten()
    {
        using var person = await PersonAsync();
        var first = (await SavedAsync(person.Client, Cell(person.Code, 0, 8))).Cells[0].RowVersion;
        await SavedAsync(person.Client, Cell(person.Code, 0, 6, rowVersion: first)); // another tab

        var stale = await SaveAsync(person.Client, Cell(person.Code, 0, 5, rowVersion: first));
        var blind = await SaveAsync(person.Client, Cell(person.Code, 0, 4));

        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("51906#/cells/0", await ProjectTests.ProblemsAsync(stale));
        Assert.Contains("saved now: 6.00 hours", await stale.Content.ReadAsStringAsync(Ct));
        Assert.Equal("51906#/cells/0", await ProjectTests.ProblemsAsync(blind));
        Assert.Equal(6m, (await WeekAsync(person.Client)).Total);
    }

    [Fact]
    public async Task TheApiGivesEveryProblemOfTheRequestAtOnce()
    {
        using var person = await PersonAsync();
        var future = new SaveWeek.CellInput(person.Code, CompanyCalendar.Today(TimeProvider.System).AddDays(1), 1);

        var response = await SaveAsync(
            person.Client,
            Cell(person.Code, 0, 7.3m),
            Cell(person.Code, 1, 25),
            Cell(person.Code, 2, 1, new string('x', 501)),
            Cell(person.Code, 3, 2),
            Cell(person.Code.ToLowerInvariant(), 3, 3),
            future
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "51001#/cells/0/hours 51001#/cells/1/hours 51003#/cells/2/note 51002#/cells/3 51002#/cells/4 51004#/cells/5/day",
            await ProjectTests.ProblemsAsync(response)
        );
        Assert.Equal(0, await WritesAsync(person.EmployeeId));
    }

    [Fact]
    public async Task TheProcedureChecksTheRequestAgain()
    {
        using var person = await PersonAsync();
        object CellOf(int day, int minutes, string? note = null) =>
            new
            {
                projectCode = person.Code,
                day = Monday.AddDays(day),
                minutes,
                note,
            };

        Assert.Equal("51007#/cells", Numbers(await ProcedureAsync(person.AccountId, [])));
        Assert.Equal(
            "51001#/cells/0/hours 51001#/cells/1/hours 51007#/cells/2/day 51002#/cells/3 51003#/cells/3/note 51002#/cells/4",
            Numbers(
                await ProcedureAsync(
                    person.AccountId,
                    [CellOf(0, 7), CellOf(1, 1445), CellOf(7, 60), CellOf(2, 60, new string('x', 501)), CellOf(2, 30)]
                )
            )
        );
        Assert.Equal("", Numbers(await ProcedureAsync(person.AccountId, [CellOf(0, 480)])));
        Assert.Equal(1, await WritesAsync(person.EmployeeId));
    }

    [Fact]
    public async Task OnlyAProjectThePersonIsAssignedToAndThatIsActive()
    {
        using var person = await PersonAsync();
        var notAssigned = await ActiveProjectAsync();
        var onHold = await ActiveProjectAsync();
        await CallAsync(new AssignmentCreate(person.EmployeeId, onHold, Monday.AddDays(-30)));
        await CallAsync(new ProjectStatusChange(onHold, ProjectStatus.OnHold));
        var ended = await ActiveProjectAsync();
        await CallAsync(new AssignmentCreate(person.EmployeeId, ended, Monday.AddDays(-30), Monday.AddDays(1)));

        var response = await SaveAsync(
            person.Client,
            Cell(notAssigned, 0, 1),
            Cell(onHold, 0, 1),
            Cell(ended, 1, 1),
            Cell(ended, 2, 1),
            Cell("NO-SUCH-PROJECT", 0, 1)
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            "51005#/cells/0 51006#/cells/1 51005#/cells/3 51005#/cells/4",
            await ProjectTests.ProblemsAsync(response)
        );
    }

    [Fact]
    public async Task ADayHasAtMost24HoursOfAllProjects()
    {
        using var person = await PersonAsync();
        var second = await ActiveProjectAsync();
        await CallAsync(new AssignmentCreate(person.EmployeeId, second, Monday.AddDays(-30)));
        await SavedAsync(person.Client, Cell(person.Code, 0, 14));

        var over = await SaveAsync(person.Client, Cell(second, 0, 10.25m));
        var moved = await SaveAsync(person.Client, Cell(person.Code, 0, 4), Cell(second, 0, 20)); // no row versions

        Assert.Equal("51008#/cells/0/hours", await ProjectTests.ProblemsAsync(over));
        Assert.Contains("would have 24.25 hours, above 24; saved now: 14.00", await over.Content.ReadAsStringAsync(Ct));
        Assert.Equal("51906#/cells/0", await ProjectTests.ProblemsAsync(moved)); // the 14 was read, so it needs its version
        var version = (await WeekAsync(person.Client))
            .Rows.Single(r => r.ProjectCode == person.Code)
            .Cells[0]
            .RowVersion;
        var both = await SavedAsync(person.Client, Cell(person.Code, 0, 4, rowVersion: version), Cell(second, 0, 20));
        Assert.Equal(24m, both.Days[0].Hours);
    }

    [Fact]
    public async Task UnchangedCellsAreNotCheckedAgain()
    {
        using var person = await PersonAsync();
        var saved = await SavedAsync(person.Client, Cell(person.Code, 0, 8));
        await CallAsync(new ProjectStatusChange(person.Code, ProjectStatus.OnHold));

        var again = await SavedAsync(person.Client, Cell(person.Code, 0, 8, rowVersion: saved.Cells[0].RowVersion));

        Assert.Equal(8m, again.Total);
    }

    [Fact]
    public async Task ASentMonthDoesNotChange()
    {
        using var person = await PersonAsync();

        var saved = await SavedAsync(person.Client, Cell(person.Code, 0, 8));
        await api.ExecuteSqlAsync(
            "UPDATE app.months SET status = 'submitted' WHERE employee_id = @id",
            new { id = person.EmployeeId }
        );

        var response = await SaveAsync(person.Client, Cell(person.Code, 0, 0, rowVersion: saved.Cells[0].RowVersion));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("51901#/cells/0", await ProjectTests.ProblemsAsync(response));
        Assert.Contains((await WeekAsync(person.Client)).Months, m => m.Status == "submitted");
    }

    [Fact]
    public async Task HoursKeepTheirAssignmentAndTheirProject()
    {
        using var person = await PersonAsync();
        await SavedAsync(person.Client, Cell(person.Code, 1, 8), Cell(person.Code, 3, 2));
        var assignmentId = await api.QuerySingleAsync<long>(
            "SELECT id FROM app.assignments WHERE employee_id = @id",
            new { id = person.EmployeeId }
        );

        var shortened = await Record.ExceptionAsync(() =>
            CallAsync(new AssignmentDatesChange(assignmentId, Monday.AddDays(2), Monday.AddDays(2)))
        );
        var deleted = await Record.ExceptionAsync(() => CallAsync(new AssignmentDelete(assignmentId)));
        await api.ExecuteSqlAsync(
            "UPDATE app.projects SET ends_on = @day WHERE code = @code",
            new { day = Monday.ToDateTime(TimeOnly.MinValue), code = person.Code }
        ); // past the procedures, which would not allow it
        var closed = await Record.ExceptionAsync(() =>
            CallAsync(new ProjectStatusChange(person.Code, ProjectStatus.Closed))
        );

        var problems = ((RefusedException)shortened!).Problems;
        Assert.Equal([(51026, "#/from"), (51026, "#/to")], problems.Select(p => (p.Number, p.Pointer)));
        Assert.Contains(Monday.AddDays(1).ToString("yyyy-MM-dd"), problems[0].Detail);
        Assert.Contains(Monday.AddDays(3).ToString("yyyy-MM-dd"), problems[1].Detail);
        Assert.Equal(51027, ((RefusedException)deleted!).Problems[0].Number);
        Assert.Equal(51907, ((RefusedException)closed!).Problems[0].Number);
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await api.Client()
            .PutAsJsonAsync(ApiEndpoints.Hours.WeekOf(Monday), new SaveWeek.Request([Cell("X", 0, 1)]), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
