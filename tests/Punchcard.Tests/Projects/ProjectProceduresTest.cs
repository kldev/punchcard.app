using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Features.Projects;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Projects;

/// <summary>The project procedures and table themselves: the whole status flow, and rules the API never lets through.</summary>
[Collection(ApiCollection.Name)]
public sealed class ProjectProceduresTest(ApiFactory api)
{
    private static readonly DateOnly StartsOn = new(2026, 9, 1);

    private Task<T> CallAsync<T>(IProcedure<T> procedure) =>
        api.Services.GetRequiredService<IServiceScopeFactory>().RunAsync((db, _) => db.CallAsync(procedure, Ct), Ct);

    private static string NewCode() => $"F-{Guid.NewGuid():N}".ToUpperInvariant()[..16];

    /// <summary>A project in the status given, reached through the flow.</summary>
    private async Task<string> ProjectInAsync(string status)
    {
        var code = NewCode();
        await CallAsync(new ProjectCreate(code, "Flow", StartsOn));
        var path = status switch
        {
            ProjectStatus.Planned => [],
            ProjectStatus.Active => [ProjectStatus.Active],
            ProjectStatus.OnHold => [ProjectStatus.Active, ProjectStatus.OnHold],
            _ => new[] { ProjectStatus.Closed },
        };
        foreach (var step in path)
            await CallAsync(new ProjectStatusChange(code, step));
        return code;
    }

    public static TheoryData<string, string, int?> Flow =>
        new()
        {
            // from, to, the refusal or null when allowed
            { ProjectStatus.Planned, ProjectStatus.Active, null },
            { ProjectStatus.Planned, ProjectStatus.OnHold, 51903 },
            { ProjectStatus.Planned, ProjectStatus.Closed, null },
            { ProjectStatus.Active, ProjectStatus.Planned, 51903 },
            { ProjectStatus.Active, ProjectStatus.OnHold, null },
            { ProjectStatus.Active, ProjectStatus.Closed, null },
            { ProjectStatus.OnHold, ProjectStatus.Planned, 51903 },
            { ProjectStatus.OnHold, ProjectStatus.Active, null },
            { ProjectStatus.OnHold, ProjectStatus.Closed, null },
            { ProjectStatus.Closed, ProjectStatus.Planned, 51903 },
            { ProjectStatus.Closed, ProjectStatus.Active, 51903 },
            { ProjectStatus.Closed, ProjectStatus.OnHold, 51903 },
        };

    [Theory]
    [MemberData(nameof(Flow))]
    public async Task EveryStatusWithEveryChange(string from, string to, int? refusal)
    {
        var code = await ProjectInAsync(from);

        var exception = await Record.ExceptionAsync(() => CallAsync(new ProjectStatusChange(code, to)));

        Assert.Equal(refusal, (exception as RefusedException)?.Problems[0].Number);
    }

    [Fact]
    public async Task ProcedureGivesEveryProblemOfACreateAtOnce()
    {
        var refused = await Assert.ThrowsAsync<RefusedException>(() =>
            CallAsync(new ProjectCreate("x", "   ", StartsOn, StartsOn.AddDays(-1), 20))
        );

        Assert.Equal(
            [(51020, "#/code"), (51021, "#/name"), (51022, "#/endsOn"), (51023, "#/plannedHours")],
            refused.Problems.Select(p => (p.Number, p.Pointer))
        );
    }

    [Theory]
    [InlineData("AB-")]
    [InlineData("A1-2")]
    [InlineData("ZZ")]
    public async Task TheTableTakesEveryValidCode(string prefix)
    {
        var code = $"{prefix}{Guid.NewGuid():N}".ToUpperInvariant()[..12];

        Assert.True(await CallAsync(new ProjectCreate(code, "Valid", StartsOn)) > 0);
    }

    [Theory]
    [InlineData("ab-1")]
    [InlineData("A_B")]
    [InlineData("9A")]
    public async Task TheTableRefusesAnInvalidCodeWhateverWritesIt(string code)
    {
        var refused = await Assert.ThrowsAsync<SqlException>(() =>
            api.ExecuteSqlAsync(
                "INSERT app.projects (code, name, starts_on) VALUES (@code, N'Direct', '2026-09-01')",
                new { code }
            )
        );

        Assert.Contains("ck_projects_code", refused.Message);
    }

    [Fact]
    public async Task TheChangeIsAuditedWithWhoMadeIt()
    {
        var code = await ProjectInAsync(ProjectStatus.Planned);

        Assert.True(await CallAsync(new ProjectRename(code, "Renamed")));

        Assert.Equal(
            await api.SystemAccountIdAsync(),
            await api.QuerySingleAsync<long>(
                """
                SELECT TOP (1) l.changed_by FROM audit.change_log AS l JOIN app.projects AS p ON p.id = l.row_id
                WHERE l.table_name = 'app.projects' AND l.action = 'update' AND p.code = @code ORDER BY l.id DESC
                """,
                new { code }
            )
        );
    }
}
