using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Months;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Months;

/// <summary>GET /api/my/months: the signed-in person's own months, newest first.</summary>
[Collection(ApiCollection.Name)]
public sealed class ListMyMonthsTest(ApiFactory api)
{
    /// <summary>The first day of this month: never in the future, and in the person's assignment.</summary>
    private static readonly DateOnly ThisMonth = MonthTests.LastMonth.AddMonths(1);

    private static async Task<SliceResponse<ListMyMonths.Response>> ListAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<SliceResponse<ListMyMonths.Response>>(ApiEndpoints.Months.MyList + query, Ct))!;

    /// <summary>A person with 8 hours in last month, sent, and 3 hours in this month, draft.</summary>
    private async Task<Person> TwoMonthsAsync()
    {
        var person = await api.SentAsync();
        await person.SaveHoursAsync(3, ThisMonth);
        return person;
    }

    [Fact]
    public async Task GivesOwnMonthsNewestFirstWithStatusHoursAndVersion()
    {
        using var ada = await TwoMonthsAsync();
        using var other = await TwoMonthsAsync();

        var list = await ListAsync(ada.Client);

        Assert.False(list.HasMore);
        Assert.Equal(
            [(ThisMonth, MonthStatus.Draft, 3m), (MonthTests.LastMonth, MonthStatus.Submitted, 8m)],
            list.Content.Select(m => (m.Month, m.Status, m.Hours))
        );
        var sent = await ada.MonthAsync();
        Assert.Equal(sent.RowVersion, list.Content[1].RowVersion);
        Assert.Equal(sent.StatusChangedAt, list.Content[1].StatusChangedAt);
    }

    [Fact]
    public async Task AMonthWithoutHoursIsNotListed()
    {
        using var person = await api.PersonAsync();

        Assert.Empty((await ListAsync(person.Client)).Content);
    }

    [Fact]
    public async Task FiltersByStatus()
    {
        using var ada = await TwoMonthsAsync();

        var sent = await ListAsync(ada.Client, "?status=submitted");
        var both = await ListAsync(ada.Client, "?status=submitted&status=draft");
        var none = await ListAsync(ada.Client, "?status=approved");

        Assert.Equal([MonthTests.LastMonth], sent.Content.Select(m => m.Month));
        Assert.Equal(2, both.Content.Count);
        Assert.Empty(none.Content);
    }

    [Fact]
    public async Task SlicesNewestFirst()
    {
        using var ada = await TwoMonthsAsync();

        var one = await ListAsync(ada.Client, "?pageSize=1");
        var two = await ListAsync(ada.Client, "?pageSize=1&page=2");

        Assert.Equal((ThisMonth, true), (one.Content.Single().Month, one.HasMore));
        Assert.Equal((MonthTests.LastMonth, false), (two.Content.Single().Month, two.HasMore));
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=101")]
    [InlineData("?status=sent")]
    public async Task AnInvalidQueryIs400(string query)
    {
        using var person = await api.PersonAsync();

        var response = await person.Client.GetAsync(ApiEndpoints.Months.MyList + query, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await api.Client().GetAsync(ApiEndpoints.Months.MyList, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
