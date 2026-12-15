using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Features.Assignments;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Features.Employees;
using Punchcard.Api.Features.Projects;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Assignments;

/// <summary>
/// /api/assignments over HTTP: assign, re-date, remove, read; the dates of the project and the employment, overlaps,
/// closing a project, the person's own assignments, roles.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class AssignmentsTest(ApiFactory api)
{
    private static readonly DateOnly ProjectStart = ProjectTests.StartsOn; // 2026-09-01; employees start 2026-01-01

    private Task<T> CallAsync<T>(IProcedure<T> procedure) =>
        api.Services.GetRequiredService<IServiceScopeFactory>().RunAsync((db, _) => db.CallAsync(procedure, Ct), Ct);

    private Task<long> NewEmployeeAsync() => api.CreateEmployeeAsync(TestAccounts.NewUsername("as"), Ct);

    private static Task<HttpResponseMessage> AssignAsync(
        HttpClient client,
        long employeeId,
        string code,
        DateOnly from,
        DateOnly? to = null
    ) =>
        client.PostAsJsonAsync(
            ApiEndpoints.Assignments.Create,
            new CreateAssignment.Request(employeeId, code, from, to),
            Ct
        );

    private static async Task<long> AssignedAsync(
        HttpClient client,
        long employeeId,
        string code,
        DateOnly from,
        DateOnly? to = null
    )
    {
        var response = await AssignAsync(client, employeeId, code, from, to);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreateAssignment.Response>(Ct))!.Id;
    }

    private static Task<HttpResponseMessage> DatesAsync(HttpClient client, long id, DateOnly from, DateOnly? to) =>
        client.PutAsJsonAsync(ApiEndpoints.Assignments.DatesOf(id), new ChangeAssignmentDates.Request(from, to), Ct);

    private static async Task<ListAssignments.Response> GetAsync(HttpClient client, long id) =>
        (await client.GetFromJsonAsync<ListAssignments.Response>(ApiEndpoints.Assignments.OneOf(id), Ct))!;

    private static async Task<SliceResponse<ListAssignments.Response>> ListAsync(HttpClient client, string query) =>
        (
            await client.GetFromJsonAsync<SliceResponse<ListAssignments.Response>>(
                $"{ApiEndpoints.Assignments.List}?{query}",
                Ct
            )
        )!;

    private Task<int> CountAsync(long employeeId) =>
        api.QuerySingleAsync<int>(
            "SELECT COUNT(*) FROM app.assignments WHERE employee_id = @employeeId",
            new { employeeId }
        );

    [Fact]
    public async Task AssignedReadAndReDated()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var code = await ProjectTests.NewProjectAsync(client);
        var employeeId = await NewEmployeeAsync();

        var response = await AssignAsync(client, employeeId, code.ToLowerInvariant(), ProjectStart);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<CreateAssignment.Response>(Ct))!.Id;
        Assert.Equal(ApiEndpoints.Assignments.OneOf(id), response.Headers.Location?.OriginalString);

        var assignment = await GetAsync(client, id);
        Assert.Equal(
            (employeeId, code, $"Project {code}", ProjectStatus.Planned, ProjectStart, (DateOnly?)null),
            (
                assignment.EmployeeId,
                assignment.ProjectCode,
                assignment.ProjectName,
                assignment.ProjectStatus,
                assignment.From,
                assignment.To
            )
        );

        var to = new DateOnly(2026, 10, 31);
        Assert.Equal(HttpStatusCode.NoContent, (await DatesAsync(client, id, ProjectStart, to)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await DatesAsync(client, id, ProjectStart, to)).StatusCode);
        Assert.Equal(to, (await GetAsync(client, id)).To);
        Assert.Equal(
            1,
            await api.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM audit.change_log WHERE table_name = 'app.assignments' AND action = 'update' AND row_id = @id",
                new { id }
            )
        );
    }

    [Fact]
    public async Task OneAfterAnotherButNeverOverlapping()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var code = await ProjectTests.NewProjectAsync(client);
        var employeeId = await NewEmployeeAsync();
        var first = await AssignedAsync(client, employeeId, code, ProjectStart, new(2026, 9, 30));

        var overlapping = await AssignAsync(client, employeeId, code, new(2026, 9, 30));
        var next = await AssignedAsync(client, employeeId, code, new(2026, 10, 1));
        var stretched = await DatesAsync(client, first, ProjectStart, new(2026, 10, 1));

        Assert.Equal(HttpStatusCode.BadRequest, overlapping.StatusCode);
        Assert.Equal("51025#/from", await ProjectTests.ProblemsAsync(overlapping));
        Assert.Equal("51025#/from", await ProjectTests.ProblemsAsync(stretched));
        Assert.Equal(2, await CountAsync(employeeId));

        // Another person, or the same person on another project, is no overlap.
        Assert.True(next > first);
        await AssignedAsync(client, await NewEmployeeAsync(), code, ProjectStart);
        await AssignedAsync(client, employeeId, await ProjectTests.NewProjectAsync(client), ProjectStart);
    }

    [Fact]
    public async Task OutsideTheProjectOrTheEmploymentIs400AllAtOnce()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var code = await ProjectTests.NewProjectAsync(client);
        Assert.Equal(
            HttpStatusCode.NoContent,
            (
                await client.PutAsJsonAsync(
                    ApiEndpoints.Projects.DatesOf(code),
                    new ChangeProjectDates.Request(ProjectStart, new(2026, 12, 31)),
                    Ct
                )
            ).StatusCode
        );
        var employeeId = await NewEmployeeAsync();
        await CallAsync(new EmployeeEmploymentChange(employeeId, new(2026, 10, 1), new(2026, 11, 30)));

        var open = await AssignAsync(client, employeeId, code, new(2026, 8, 1));
        var backwards = await AssignAsync(client, employeeId, code, new(2026, 10, 10), new(2026, 10, 9));

        Assert.Equal("51024#/from 51024#/to 51024#/from 51024#/to", await ProjectTests.ProblemsAsync(open));
        Assert.Equal("51022#/to", await ProjectTests.ProblemsAsync(backwards));
        Assert.Equal(0, await CountAsync(employeeId));
        await AssignedAsync(client, employeeId, code, new(2026, 10, 1), new(2026, 11, 30));
    }

    [Fact]
    public async Task ProjectAndEmploymentDatesKeepTheAssignmentsInside()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var code = await ProjectTests.NewProjectAsync(client);
        var employeeId = await NewEmployeeAsync();
        await AssignedAsync(client, employeeId, code, new(2026, 10, 1));

        var later = await client.PutAsJsonAsync(
            ApiEndpoints.Projects.DatesOf(code),
            new ChangeProjectDates.Request(new(2026, 10, 2), new(2026, 12, 31)),
            Ct
        );
        var employment = await Record.ExceptionAsync(() =>
            CallAsync(new EmployeeEmploymentChange(employeeId, TestAccounts.EmployedFrom, new(2026, 12, 31)))
        );

        Assert.Equal("51024#/startsOn 51024#/endsOn", await ProjectTests.ProblemsAsync(later));
        Assert.Equal(
            [(51024, "#/employedTo")],
            ((RefusedException)employment!).Problems.Select(p => (p.Number, p.Pointer))
        );
        Assert.Equal(
            ProjectStart,
            (await client.GetFromJsonAsync<ListProjects.Response>(ApiEndpoints.Projects.OneOf(code), Ct))!.StartsOn
        );
    }

    [Fact]
    public async Task ClosingAProjectEndsItsAssignmentsAndRemovesThoseNotStarted()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var code = await ProjectTests.NewProjectAsync(client);
        var lastDay = new DateOnly(2026, 11, 30);
        await client.PutAsJsonAsync(
            ApiEndpoints.Projects.DatesOf(code),
            new ChangeProjectDates.Request(ProjectStart, lastDay),
            Ct
        );
        var (a, b, c) = (await NewEmployeeAsync(), await NewEmployeeAsync(), await NewEmployeeAsync());
        var ended = await AssignedAsync(client, a, code, ProjectStart, new(2026, 9, 30));
        var running = await AssignedAsync(client, b, code, ProjectStart, lastDay);
        await AssignedAsync(client, c, code, new(2026, 11, 1), lastDay);
        await CallAsync(new AssignmentDatesChange(running, ProjectStart, lastDay));

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await ProjectTests.StatusAsync(client, code, ProjectStatus.Closed)).StatusCode
        );

        Assert.Equal(new DateOnly(2026, 9, 30), (await GetAsync(client, ended)).To);
        Assert.Equal(ProjectStatus.Closed, (await GetAsync(client, running)).ProjectStatus);
        var refused = new[]
        {
            await AssignAsync(client, a, code, ProjectStart),
            await DatesAsync(client, ended, ProjectStart, null),
            await client.DeleteAsync(ApiEndpoints.Assignments.OneOf(ended), Ct),
        };
        foreach (var response in refused)
            Assert.Equal(
                (HttpStatusCode.Conflict, "51912"),
                (response.StatusCode, await ProjectTests.ProblemsAsync(response))
            );
    }

    [Fact]
    public async Task ClosingAnOpenProjectEndsItAndItsOpenAssignments()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var code = await ProjectTests.NewProjectAsync(client);
        var employeeId = await NewEmployeeAsync();
        var open = await AssignedAsync(client, employeeId, code, ProjectStart);
        var future = await AssignedAsync(client, await NewEmployeeAsync(), code, new(2099, 1, 1));
        var today = await api.QuerySingleAsync<DateTime>("SELECT CAST(today AS datetime2) FROM app.company_today()");

        await ProjectTests.StatusAsync(client, code, ProjectStatus.Closed);

        var lastDay = (
            await client.GetFromJsonAsync<ListProjects.Response>(ApiEndpoints.Projects.OneOf(code), Ct)
        )!.EndsOn;
        Assert.Equal(DateOnly.FromDateTime(today), lastDay);
        Assert.Equal(lastDay, (await GetAsync(client, open)).To);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync(ApiEndpoints.Assignments.OneOf(future), Ct)).StatusCode
        );
        Assert.Equal(
            1,
            await api.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM audit.change_log WHERE table_name = 'app.assignments' AND action = 'delete' AND row_id = @future",
                new { future }
            )
        );
    }

    [Fact]
    public async Task RemovedWhenMadeByMistake()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var employeeId = await NewEmployeeAsync();
        var id = await AssignedAsync(client, employeeId, await ProjectTests.NewProjectAsync(client), ProjectStart);

        var removed = await client.DeleteAsync(ApiEndpoints.Assignments.OneOf(id), Ct);
        var again = await client.DeleteAsync(ApiEndpoints.Assignments.OneOf(id), Ct);

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal((HttpStatusCode.NotFound, "51402"), (again.StatusCode, await ProjectTests.ProblemsAsync(again)));
        Assert.Equal(0, await CountAsync(employeeId));
    }

    [Fact]
    public async Task MissingEmployeeProjectOrAssignmentIs404()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var code = await ProjectTests.NewProjectAsync(client);

        var employee = await AssignAsync(client, long.MaxValue, code, ProjectStart);
        var project = await AssignAsync(client, await NewEmployeeAsync(), "NOPE-NOPE-NOPE-1", ProjectStart);
        var badCode = await AssignAsync(client, await NewEmployeeAsync(), "1 nope", ProjectStart);
        var assignment = await client.GetAsync(ApiEndpoints.Assignments.OneOf(long.MaxValue), Ct);
        var dates = await DatesAsync(client, long.MaxValue, ProjectStart, null);

        Assert.Equal("51404", await ProjectTests.ProblemsAsync(employee));
        Assert.Equal("51401", await ProjectTests.ProblemsAsync(project));
        Assert.Equal("51401", await ProjectTests.ProblemsAsync(badCode));
        Assert.Equal("51402", await ProjectTests.ProblemsAsync(assignment));
        Assert.Equal("51402", await ProjectTests.ProblemsAsync(dates));
        Assert.All([employee, project, badCode, assignment, dates], r =>
            Assert.Equal(HttpStatusCode.NotFound, r.StatusCode)
        );
    }

    [Fact]
    public async Task ListedByProjectEmployeeAndDay()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var code = await ProjectTests.NewProjectAsync(client);
        var (a, b) = (await NewEmployeeAsync(), await NewEmployeeAsync());
        var first = await AssignedAsync(client, a, code, ProjectStart, new(2026, 9, 30));
        var second = await AssignedAsync(client, a, code, new(2026, 10, 1));
        var other = await AssignedAsync(client, b, code, new(2026, 9, 15));

        long[] Ids(SliceResponse<ListAssignments.Response> slice) => [.. slice.Content.Select(x => x.Id)];
        Assert.Equal([first, other, second], Ids(await ListAsync(client, $"project={code.ToLowerInvariant()}")));
        Assert.Equal([first, second], Ids(await ListAsync(client, $"project={code}&employeeId={a}")));
        Assert.Equal([first, other], Ids(await ListAsync(client, $"project={code}&on=2026-09-30")));
        Assert.Equal([other, second], Ids(await ListAsync(client, $"project={code}&on=2026-10-01")));
        var page = await ListAsync(client, $"project={code}&pageSize=2");
        Assert.Equal([first, other], Ids(page));
        Assert.True(page.HasMore);
    }

    [Fact]
    public async Task EveryoneReadsTheirOwnAssignmentsOnly()
    {
        using var manager = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var code = await ProjectTests.NewProjectAsync(manager);
        var username = TestAccounts.NewUsername("mine");
        await api.CreateAccountAsync(username, Ct);
        var employeeId = await api.QuerySingleAsync<long>(
            "SELECT employee_id FROM app.accounts WHERE username = @username",
            new { username }
        );
        var ended = await AssignedAsync(manager, employeeId, code, ProjectStart, new(2026, 9, 30));
        var running = await AssignedAsync(manager, employeeId, code, new(2026, 10, 1));
        await AssignedAsync(manager, await NewEmployeeAsync(), code, ProjectStart);
        using var employee = api.Client();
        (
            await employee.PostAsJsonAsync(
                ApiEndpoints.Auth.SignIn,
                new SignIn.Request(username, TestAccounts.Password),
                Ct
            )
        ).EnsureSuccessStatusCode();

        var all = await employee.GetFromJsonAsync<ListAssignments.Response[]>(ApiEndpoints.Assignments.Mine, Ct);
        var on = await employee.GetFromJsonAsync<ListAssignments.Response[]>(
            $"{ApiEndpoints.Assignments.Mine}?on=2026-12-15",
            Ct
        );
        var forbidden = new[]
        {
            await employee.GetAsync(ApiEndpoints.Assignments.List, Ct),
            await employee.GetAsync(ApiEndpoints.Assignments.OneOf(running), Ct),
            await AssignAsync(employee, employeeId, code, new(2026, 12, 1)),
            await DatesAsync(employee, running, new(2026, 10, 1), null),
            await employee.DeleteAsync(ApiEndpoints.Assignments.OneOf(running), Ct),
        };

        Assert.Equal([ended, running], all!.Select(x => x.Id));
        Assert.Equal([running], on!.Select(x => x.Id));
        Assert.All(forbidden, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await api.Client().GetAsync(ApiEndpoints.Assignments.Mine, Ct)).StatusCode
        );
    }
}
