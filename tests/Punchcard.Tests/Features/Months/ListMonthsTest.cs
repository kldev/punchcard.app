using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Months;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Months;

/// <summary>GET /api/months: the sent months waiting for the signed-in person's decision.</summary>
[Collection(ApiCollection.Name)]
public sealed class ListMonthsTest(ApiFactory api)
{
    private static async Task<SliceResponse<ListMonths.Response>> ListAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<SliceResponse<ListMonths.Response>>(ApiEndpoints.Months.List + query, Ct))!;

    [Fact]
    public async Task ASupervisorSeesTheSentMonthsOfTheirPeopleOnly()
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.SentAsync(boss);
        using var ben = await api.SentAsync(boss);
        using var drafted = await api.PersonAsync();
        await api.SuperviseAsync(drafted, boss);
        await drafted.SaveHoursAsync(4);
        using var stranger = await api.SentAsync();

        var list = await ListAsync(boss.Client);

        Assert.False(list.HasMore);
        Assert.Equal([ada.EmployeeId, ben.EmployeeId], list.Content.Select(m => m.EmployeeId).Order());
        Assert.All(list.Content, m =>
            Assert.Equal((MonthTests.LastMonth, MonthStatus.Submitted, 8m), (m.Month, m.Status, m.Hours))
        );
        var adaMonth = await ada.MonthAsync();
        Assert.Equal(adaMonth.RowVersion, list.Content.Single(m => m.EmployeeId == ada.EmployeeId).RowVersion);
    }

    [Fact]
    public async Task SlicesInOrderOfMonthAndName()
    {
        using var boss = await api.PersonAsync();
        using var first = await api.SentAsync(boss);
        using var second = await api.SentAsync(boss);
        var names = (await ListAsync(boss.Client)).Content.Select(m => m.EmployeeName).ToList();

        var one = await ListAsync(boss.Client, "?pageSize=1");
        var two = await ListAsync(boss.Client, "?pageSize=1&page=2");

        Assert.Equal(names.Order(StringComparer.Ordinal), names);
        Assert.Equal((names[0], true), (one.Content.Single().EmployeeName, one.HasMore));
        Assert.Equal((names[1], false), (two.Content.Single().EmployeeName, two.HasMore));
    }

    [Fact]
    public async Task ANewSupervisorSeesTheMonthAndTheFormerOneNoLonger()
    {
        using var former = await api.PersonAsync();
        using var current = await api.PersonAsync();
        using var ada = await api.SentAsync(former);

        await api.SuperviseAsync(ada, current);

        Assert.Empty((await ListAsync(former.Client)).Content);
        Assert.Equal([ada.EmployeeId], (await ListAsync(current.Client)).Content.Select(m => m.EmployeeId));
    }

    [Fact]
    public async Task AnOwnerSeesPeopleWithoutASupervisorButNotTheirOwnMonth()
    {
        using var owner = await api.PersonAsync(AccountRole.Owner);
        await owner.SaveHoursAsync(8);
        await owner.SendMonthAsync();
        using var boss = await api.PersonAsync();
        using var supervised = await api.SentAsync(boss);
        using var alone = await api.SentAsync();

        var ids = new List<long>();
        for (var page = 1; ; page++)
        {
            var slice = await ListAsync(owner.Client, $"?pageSize=100&page={page}");
            ids.AddRange(slice.Content.Select(m => m.EmployeeId));
            if (!slice.HasMore)
                break;
        }

        Assert.Contains(alone.EmployeeId, ids);
        Assert.DoesNotContain(supervised.EmployeeId, ids);
        Assert.DoesNotContain(owner.EmployeeId, ids);
        Assert.Empty((await ListAsync(alone.Client)).Content); // nobody reports to them
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=101")]
    public async Task AnInvalidSliceIs400(string query)
    {
        using var person = await api.PersonAsync();

        var response = await person.Client.GetAsync(ApiEndpoints.Months.List + query, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await api.Client().GetAsync(ApiEndpoints.Months.List, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
