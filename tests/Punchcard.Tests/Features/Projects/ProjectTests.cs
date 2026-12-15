using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Projects;

/// <summary>Helpers of the project tests: unique codes, requests and the problems of an answer.</summary>
internal static class ProjectTests
{
    public static readonly DateOnly StartsOn = new(2026, 9, 1);

    /// <summary>A code no other test uses: the prefix, a dash and upper-case hex, 20 characters at most.</summary>
    public static string NewCode(string prefix = "T") => $"{prefix}-{Guid.NewGuid():N}".ToUpperInvariant()[..16];

    public static Task<HttpResponseMessage> CreateAsync(
        HttpClient client,
        string code,
        string? name = null,
        DateOnly? startsOn = null,
        DateOnly? endsOn = null,
        decimal? plannedHours = null
    ) =>
        client.PostAsJsonAsync(
            ApiEndpoints.Projects.Create,
            new CreateProject.Request(code, name ?? $"Project {code}", startsOn ?? StartsOn, endsOn, plannedHours),
            Ct
        );

    /// <summary>A new planned project through the API of a manager or an owner; its code.</summary>
    public static async Task<string> NewProjectAsync(HttpClient client, decimal? plannedHours = null)
    {
        var code = NewCode();
        var response = await CreateAsync(client, code, plannedHours: plannedHours);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return code;
    }

    public static Task<HttpResponseMessage> StatusAsync(HttpClient client, string code, string status) =>
        client.PutAsJsonAsync(ApiEndpoints.Projects.StatusOf(code), new ChangeProjectStatus.Request(status), Ct);

    /// <summary>The problems of an answer as "51020#/code 51021#/name"; a problem without a pointer is its number.</summary>
    public static async Task<string> ProblemsAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return string.Join(
            " ",
            problem
                .RootElement.GetProperty("problems")
                .EnumerateArray()
                .Select(p =>
                    $"{p.GetProperty("number").GetInt32()}{(p.TryGetProperty("pointer", out var pointer) ? pointer.GetString() : "")}"
                )
        );
    }

    public static Task<int> UpdatesAsync(this ApiFactory api, string code) =>
        api.QuerySingleAsync<int>(
            """
            SELECT COUNT(*) FROM audit.change_log AS l JOIN app.projects AS p ON p.id = l.row_id
            WHERE l.table_name = 'app.projects' AND l.action = 'update' AND p.code = @code
            """,
            new { code }
        );
}
