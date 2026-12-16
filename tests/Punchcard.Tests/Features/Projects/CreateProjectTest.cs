using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Projects;
using Punchcard.Tests.Infrastructure;
using static Punchcard.Tests.Features.Projects.ProjectTests;

namespace Punchcard.Tests.Features.Projects;

/// <summary>POST /api/projects over HTTP: a planned project, the code in upper case, all problems at once, roles.</summary>
[Collection(ApiCollection.Name)]
public sealed class CreateProjectTest(ApiFactory api)
{
    private Task<int> CountAsync(string code) =>
        api.QuerySingleAsync<int>("SELECT COUNT(*) FROM app.projects WHERE code = @code", new { code });

    [Theory]
    [InlineData(AccountRole.Manager)]
    [InlineData(AccountRole.Owner)]
    public async Task ManagerOrOwnerAddsAPlannedProject(string role)
    {
        using var client = await api.SignedInClientAsync(Ct, role);
        var code = NewCode("prj");

        var response = await CreateAsync(
            client,
            code.ToLowerInvariant(),
            "  Webshop rebuild ",
            null,
            new(2026, 12, 18),
            7.5m
        );

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<ListProjects.Response>(Ct))!;
        Assert.Equal(
            new ListProjects.Response(
                code,
                "Webshop rebuild",
                ProjectStatus.Planned,
                StartsOn,
                new(2026, 12, 18),
                7.5m,
                0,
                0
            ),
            created
        );
        Assert.Equal(ApiEndpoints.Projects.OneOf(code), response.Headers.Location?.OriginalString);
        Assert.Equal(
            (code, 450),
            await api.QuerySingleAsync<(string, int)>(
                "SELECT code, planned_minutes FROM app.projects WHERE code = @code",
                new { code }
            )
        );
        Assert.Equal(
            1,
            await api.QuerySingleAsync<int>(
                """
                SELECT COUNT(*) FROM audit.change_log AS l JOIN app.projects AS p ON p.id = l.row_id
                WHERE l.table_name = 'app.projects' AND l.action = 'insert' AND p.code = @code
                """,
                new { code }
            )
        );
    }

    [Fact]
    public async Task TakenCodeIs409InAnyCase()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var code = await NewProjectAsync(client);

        var response = await CreateAsync(client, code.ToLowerInvariant());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("51908", await ProblemsAsync(response));
        Assert.Equal(1, await CountAsync(code));
    }

    [Theory]
    [InlineData("1ABC")]
    [InlineData("A")]
    [InlineData("AB_C")]
    [InlineData("ĄB")]
    [InlineData("AB C")]
    public async Task CodeBreakingItsRuleIs400(string code)
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);

        var response = await CreateAsync(client, code);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("51020#/code", await ProblemsAsync(response));
    }

    [Fact]
    public async Task ApiProblemsComeTogetherBeforeTheProcedure()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);

        var api1 = await CreateAsync(client, "1X", plannedHours: 0.1m);
        var procedure = await CreateAsync(client, NewCode(), null, StartsOn, StartsOn.AddDays(-1));

        Assert.Equal("51020#/code 51023#/plannedHours", await ProblemsAsync(api1));
        Assert.Equal("51022#/endsOn", await ProblemsAsync(procedure));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-8)]
    [InlineData(7.3)]
    public async Task PlannedHoursNotAboveZeroOrNotInQuartersAre400(decimal hours)
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var code = NewCode();

        var response = await CreateAsync(client, code, plannedHours: hours);

        Assert.Equal("51023#/plannedHours", await ProblemsAsync(response));
        Assert.Equal(0, await CountAsync(code));
    }

    [Fact]
    public async Task TooLongCodeIs400ByField()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);

        var response = await CreateAsync(client, new string('A', ProjectColumns.Code + 1));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("Code", out _));
    }

    [Fact]
    public async Task AnEmployeeOnlyIs403AndWithoutSessionIs401()
    {
        using var employee = await api.SignedInClientAsync(Ct);
        var code = NewCode();

        var forbidden = await CreateAsync(employee, code);
        var anonymous = await CreateAsync(api.Client(), code);

        Assert.Equal((HttpStatusCode.Forbidden, "51300"), (forbidden.StatusCode, await ProblemsAsync(forbidden)));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(0, await CountAsync(code));
    }
}
