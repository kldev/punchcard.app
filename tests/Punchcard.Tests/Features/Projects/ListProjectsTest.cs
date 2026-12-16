using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Projects;
using Punchcard.Tests.Features.Months;
using Punchcard.Tests.Infrastructure;
using static Punchcard.Tests.Features.Projects.ProjectTests;

namespace Punchcard.Tests.Features.Projects;

/// <summary>GET /api/projects over HTTP: by code, search, statuses, slices.</summary>
[Collection(ApiCollection.Name)]
public sealed class ListProjectsTest(ApiFactory api)
{
    private static async Task<SliceResponse<ListProjects.Response>> GetAsync(HttpClient client, string query) =>
        (
            await client.GetFromJsonAsync<SliceResponse<ListProjects.Response>>(
                $"{ApiEndpoints.Projects.List}?{query}",
                Ct
            )
        )!;

    [Fact]
    public async Task ByCodeWithSearchStatusesAndSlices()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var prefix = NewCode("L")[..10];
        foreach (var name in new[] { "C", "A", "B" })
            Assert.Equal(
                HttpStatusCode.Created,
                (await CreateAsync(client, $"{prefix}-{name}", $"Searched {prefix}")).StatusCode
            );
        await StatusAsync(client, $"{prefix}-B", ProjectStatus.Active);

        var all = await GetAsync(client, $"search={prefix.ToLowerInvariant()}");
        var active = await GetAsync(client, $"search={prefix}&status=active");
        var planned = await GetAsync(client, $"search={prefix}&status=planned&status=on_hold");
        var first = await GetAsync(client, $"search={prefix}&pageSize=2");
        var second = await GetAsync(client, $"search={prefix}&pageSize=2&page=2");

        string[] Codes(SliceResponse<ListProjects.Response> slice) => [.. slice.Content.Select(p => p.Code[^1..])];
        Assert.Equal(["A", "B", "C"], Codes(all));
        Assert.Equal(["B"], Codes(active));
        Assert.Equal(["A", "C"], Codes(planned));
        Assert.Equal(["A", "B"], Codes(first));
        Assert.True(first.HasMore);
        Assert.Equal(["C"], Codes(second));
        Assert.False(second.HasMore);
        Assert.Equal(3, (await GetAsync(client, $"search=Searched {prefix}")).Content.Count); // the name
    }

    [Fact]
    public async Task GivesHoursOfEverybodyAndPeopleAssignedToday()
    {
        using var person = await api.PersonAsync();
        await person.SaveHoursAsync(7.5m);
        using var manager = await api.SignedInClientAsync(Ct, AccountRole.Manager);

        var project = Assert.Single((await GetAsync(manager, $"search={person.Code}")).Content);
        var one = (
            await manager.GetFromJsonAsync<ListProjects.Response>(ApiEndpoints.Projects.OneOf(person.Code), Ct)
        )!;

        Assert.Equal((7.5m, 1), (project.Hours, project.PeopleNow));
        Assert.Equal((7.5m, 1), (one.Hours, one.PeopleNow));
    }

    [Theory]
    [InlineData("status=finished", "Status")]
    [InlineData("page=0", "Page")]
    public async Task InvalidQueryIsBadRequestNamingTheField(string query, string field)
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);

        var response = await client.GetAsync($"{ApiEndpoints.Projects.List}?{query}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty(field, out _));
    }
}
