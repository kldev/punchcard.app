using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Projects;
using Punchcard.Tests.Infrastructure;
using static Punchcard.Tests.Features.Projects.ProjectTests;

namespace Punchcard.Tests.Features.Projects;

/// <summary>
/// PUT /api/projects/{code}/name, /dates, /planned-hours and /status over HTTP: each change on its own, a repeat writes
/// nothing, the status flow, a closed project stays as it is.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ChangeProjectTest(ApiFactory api)
{
    private static Task<HttpResponseMessage> RenameAsync(HttpClient client, string code, string name) =>
        client.PutAsJsonAsync(ApiEndpoints.Projects.NameOf(code), new RenameProject.Request(name), Ct);

    private static Task<HttpResponseMessage> DatesAsync(HttpClient client, string code, DateOnly from, DateOnly? to) =>
        client.PutAsJsonAsync(ApiEndpoints.Projects.DatesOf(code), new ChangeProjectDates.Request(from, to), Ct);

    private static Task<HttpResponseMessage> PlannedAsync(HttpClient client, string code, decimal? hours) =>
        client.PutAsJsonAsync(ApiEndpoints.Projects.PlannedHoursOf(code), new ChangePlannedHours.Request(hours), Ct);

    private static async Task<ListProjects.Response> GetAsync(HttpClient client, string code) =>
        (await client.GetFromJsonAsync<ListProjects.Response>(ApiEndpoints.Projects.OneOf(code), Ct))!;

    [Fact]
    public async Task EachChangeOnItsOwnAndARepeatWritesNothing()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var code = await NewProjectAsync(client, 600);
        var endsOn = new DateOnly(2027, 3, 31);

        var responses = new[]
        {
            await RenameAsync(client, code.ToLowerInvariant(), "Mobile app"),
            await RenameAsync(client, code, "Mobile app"),
            await DatesAsync(client, code, StartsOn, endsOn),
            await DatesAsync(client, code, StartsOn, endsOn),
            await PlannedAsync(client, code, 900),
            await PlannedAsync(client, code, 900),
        };

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        Assert.Equal(
            new ListProjects.Response(code, "Mobile app", ProjectStatus.Planned, StartsOn, endsOn, 900m, 0, 0),
            await GetAsync(client, code)
        );
        Assert.Equal(3, await api.UpdatesAsync(code));

        Assert.Equal(HttpStatusCode.NoContent, (await PlannedAsync(client, code, null)).StatusCode);
        Assert.Null((await GetAsync(client, code)).PlannedHours);
    }

    [Fact]
    public async Task InvalidValuesAre400()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var code = await NewProjectAsync(client);

        var dates = await DatesAsync(client, code, StartsOn, StartsOn.AddDays(-1));
        var planned = await PlannedAsync(client, code, 0.2m);
        var status = await StatusAsync(client, code, "finished");

        Assert.Equal("51022#/endsOn", await ProblemsAsync(dates));
        Assert.Equal("51023#/plannedHours", await ProblemsAsync(planned));
        Assert.Equal("51028#/status", await ProblemsAsync(status));
        Assert.Equal(0, await api.UpdatesAsync(code));
    }

    [Fact]
    public async Task StatusFollowsTheFlowAndClosedIsFinal()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var code = await NewProjectAsync(client);

        Assert.Equal(HttpStatusCode.Conflict, (await StatusAsync(client, code, ProjectStatus.OnHold)).StatusCode);
        foreach (
            var step in new[] { ProjectStatus.Active, ProjectStatus.OnHold, ProjectStatus.Active, ProjectStatus.Active }
        )
            Assert.Equal(HttpStatusCode.NoContent, (await StatusAsync(client, code, step)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await StatusAsync(client, code, ProjectStatus.Closed)).StatusCode);

        var reopen = await StatusAsync(client, code, ProjectStatus.Active);
        var rename = await RenameAsync(client, code, "Too late");
        var dates = await DatesAsync(client, code, StartsOn, null);
        var planned = await PlannedAsync(client, code, 10);

        Assert.Equal((HttpStatusCode.Conflict, "51903"), (reopen.StatusCode, await ProblemsAsync(reopen)));
        Assert.All([rename, dates, planned], r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal("51912", await ProblemsAsync(rename));
        Assert.Equal(ProjectStatus.Closed, (await GetAsync(client, code)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await StatusAsync(client, code, ProjectStatus.Closed)).StatusCode);
    }

    [Theory]
    [InlineData("NOPE-NOPE-NOPE-NOPE")]
    [InlineData("ABCDEFGHIJKLMNOPQRSTUVWXYZ")] // longer than any code: not cut to another one
    [InlineData("1-not-a-code")]
    public async Task ProjectThatDoesNotExistIs404(string code)
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);

        var responses = new[]
        {
            await client.GetAsync(ApiEndpoints.Projects.OneOf(code), Ct),
            await RenameAsync(client, code, "Name"),
            await DatesAsync(client, code, StartsOn, null),
            await PlannedAsync(client, code, 10),
            await StatusAsync(client, code, ProjectStatus.Active),
        };

        foreach (var response in responses)
            Assert.Equal((HttpStatusCode.NotFound, "51401"), (response.StatusCode, await ProblemsAsync(response)));
    }

    [Fact]
    public async Task AnEmployeeOnlyIs403()
    {
        using var manager = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var code = await NewProjectAsync(manager);
        using var employee = await api.SignedInClientAsync(Ct);

        var responses = new[]
        {
            await employee.GetAsync(ApiEndpoints.Projects.OneOf(code), Ct),
            await employee.GetAsync(ApiEndpoints.Projects.List, Ct),
            await RenameAsync(employee, code, "Name"),
            await DatesAsync(employee, code, StartsOn, null),
            await PlannedAsync(employee, code, 10),
            await StatusAsync(employee, code, ProjectStatus.Active),
        };

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
        Assert.Equal(0, await api.UpdatesAsync(code));
    }
}
