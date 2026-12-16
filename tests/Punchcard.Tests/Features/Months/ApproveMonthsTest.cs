using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Months;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Months;

/// <summary>POST /api/months/approve: several months at once, each on its own.</summary>
[Collection(ApiCollection.Name)]
public sealed class ApproveMonthsTest(ApiFactory api)
{
    private static async Task<HttpResponseMessage> ApproveAsync(
        HttpClient client,
        IEnumerable<ApproveMonths.Item> months,
        string? comment = null
    ) =>
        await client.PostAsJsonAsync(
            ApiEndpoints.Months.ApproveMany,
            new ApproveMonths.Request([.. months], comment),
            Ct
        );

    private static async Task<ApproveMonths.Item> ItemAsync(Person person) =>
        new(person.EmployeeId, MonthTests.Day, (await person.MonthAsync()).RowVersion);

    [Fact]
    public async Task TheCorrectOnesAreApprovedAndTheOthersListedWithTheReason()
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.SentAsync(boss);
        using var ben = await api.SentAsync(boss);
        using var carl = await api.SentAsync(); // not the boss's
        await boss.SaveHoursAsync(8);
        await boss.SendMonthAsync();
        var outdated = (await ItemAsync(ben)) with { RowVersion = new byte[8] };

        var response = await ApproveAsync(
            boss.Client,
            [outdated, await ItemAsync(ada), await ItemAsync(carl), await ItemAsync(boss)],
            "OK."
        );

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<ApproveMonths.Response>(Ct))!;
        var approved = Assert.Single(result.Approved);
        Assert.Equal((ada.EmployeeId, MonthStatus.Approved), (approved.EmployeeId, approved.Status));
        Assert.Equal(
            [(ben.EmployeeId, 51902), (carl.EmployeeId, 51403), (boss.EmployeeId, 51302)],
            result.Refused.Select(r => (r.EmployeeId, r.Problems[0].Number))
        );
        // What was approved stays approved; what was refused stays as it was.
        Assert.Equal(MonthStatus.Approved, (await ada.MonthAsync()).Status);
        Assert.Equal(MonthStatus.Submitted, (await ben.MonthAsync()).Status);
        Assert.Equal(approved.RowVersion, (await ada.MonthAsync()).RowVersion);
        Assert.Equal("OK.", (await ada.MonthAsync()).Comments.Last().Content);
    }

    [Fact]
    public async Task ATooLongCommentRefusesTheWholeRequest()
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.SentAsync(boss);

        var response = await ApproveAsync(boss.Client, [await ItemAsync(ada)], new string('x', 2001));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("51044#/comment", await ProjectTests.ProblemsAsync(response));
        Assert.Equal(MonthStatus.Submitted, (await ada.MonthAsync()).Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(ApproveMonths.MaxMonths + 1)]
    public async Task OneToAHundredMonths(int count)
    {
        using var boss = await api.PersonAsync();

        var response = await ApproveAsync(
            boss.Client,
            Enumerable.Range(0, count).Select(i => new ApproveMonths.Item(i + 1, MonthTests.Day, null))
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await ApproveAsync(api.Client(), [new ApproveMonths.Item(1, MonthTests.Day, null)]);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
