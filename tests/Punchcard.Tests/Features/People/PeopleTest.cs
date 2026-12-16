using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.People;
using Punchcard.Api.Security;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.People;

/// <summary>GET /api/people and GET /api/people/summary: employees with their accounts, slices, the counts.</summary>
[Collection(ApiCollection.Name)]
public sealed class PeopleTest(ApiFactory api)
{
    private static async Task<SliceResponse<ListPeople.Response>> ListAsync(HttpClient client, string query) =>
        (await client.GetFromJsonAsync<SliceResponse<ListPeople.Response>>($"{ApiEndpoints.People.List}?{query}", Ct))!;

    private static async Task<PeopleSummary.Response> SummaryAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<PeopleSummary.Response>(ApiEndpoints.People.Summary, Ct))!;

    [Fact]
    public async Task EachEmployeeWithTheirAccountOrNone()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var prefix = $"p{Guid.NewGuid():N}"[..12];
        var ada = await api.CreateEmployeeAsync($"{prefix} Ada", Ct);
        var benAccount = await api.CreateAccountForAsync(
            await api.CreateEmployeeAsync($"{prefix} Ben", Ct),
            $"{prefix}.ben",
            Ct
        );
        await api.AddRoleAsync(benAccount, AccountRole.Manager, Ct);

        var list = await ListAsync(owner, $"search={prefix}");

        Assert.Equal([$"{prefix} Ada", $"{prefix} Ben"], list.Content.Select(p => p.Employee.Name));
        Assert.Equal(ada, list.Content[0].Employee.Id);
        Assert.Null(list.Content[0].Account);
        var ben = list.Content[1].Account!;
        Assert.Equal((benAccount, $"{prefix}.ben", AccountStatus.Active), (ben.Id, ben.Username, ben.Status));
        Assert.Equal([AccountRole.Employee, AccountRole.Manager], ben.Roles);
    }

    [Fact]
    public async Task TheSearchTakesTheUsernameAndTheListComesInSlices()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var prefix = $"q{Guid.NewGuid():N}"[..12];
        foreach (var name in new[] { "Cleo", "Ada", "Ben" })
            await api.CreateAccountForAsync(
                await api.CreateEmployeeAsync($"Person {name}", Ct),
                $"{prefix}.{name.ToLowerInvariant()}",
                Ct
            );

        var first = await ListAsync(owner, $"search={prefix}&pageSize=2");
        var second = await ListAsync(owner, $"search={prefix}&pageSize=2&page=2");

        Assert.Equal(["Person Ada", "Person Ben"], first.Content.Select(p => p.Employee.Name));
        Assert.True(first.HasMore);
        Assert.Equal(["Person Cleo"], second.Content.Select(p => p.Employee.Name));
        Assert.False(second.HasMore);
    }

    [Fact]
    public async Task TheSummaryCountsEverybody()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var before = await SummaryAsync(owner);

        await api.CreateEmployeeAsync($"s{Guid.NewGuid():N}"[..12], Ct); // no account: needs attention
        using var another = await api.SignedInClientAsync(Ct, AccountRole.Owner);

        var after = await SummaryAsync(owner);
        Assert.Equal(before.People + 2, after.People);
        Assert.Equal(before.NeedAttention + 1, after.NeedAttention);
        Assert.Equal(before.ActiveOwners + 1, after.ActiveOwners);
    }

    [Fact]
    public async Task AManagerIs403()
    {
        using var manager = await api.SignedInClientAsync(Ct, AccountRole.Manager);

        Assert.Equal(HttpStatusCode.Forbidden, (await manager.GetAsync(ApiEndpoints.People.List, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.GetAsync(ApiEndpoints.People.Summary, Ct)).StatusCode);
    }
}
