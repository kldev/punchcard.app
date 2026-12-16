using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Months;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Months;

/// <summary>GET /api/my/months/{month}: a person reads their own month, its hours and its comments.</summary>
[Collection(ApiCollection.Name)]
public sealed class GetMyMonthTest(ApiFactory api)
{
    private static async Task<GetMyMonth.Response> MonthAsync(HttpClient client, DateOnly month) =>
        (await client.GetFromJsonAsync<GetMyMonth.Response>(ApiEndpoints.Months.MineOf(month), Ct))!;

    [Fact]
    public async Task AMonthWithoutHoursIsADraftWithoutAVersion()
    {
        using var person = await api.PersonAsync();

        var month = await MonthAsync(person.Client, MonthTests.Day);

        Assert.Equal(
            (MonthTests.LastMonth, MonthStatus.Draft, (byte[]?)null, (DateTime?)null, 0m),
            (month.Month, month.Status, month.RowVersion, month.StatusChangedAt, month.Hours)
        );
        Assert.Empty(month.Comments);
    }

    [Fact]
    public async Task AMonthHasItsStatusVersionHoursAndCommentsInOrder()
    {
        using var person = await api.PersonAsync();
        await person.SaveHoursAsync(7.5m);
        await person.SaveHoursAsync(2, MonthTests.LastMonth);
        await api.ExecuteSqlAsync(
            """
            INSERT app.month_comments (month_id, author_account_id, action, content)
            SELECT id, @accountId, a.action, a.content
            FROM app.months
            CROSS JOIN (VALUES (1, 'send', N'First'), (2, NULL, N'Second')) AS a (n, action, content)
            WHERE employee_id = @employeeId
            ORDER BY a.n;
            """,
            new { person.AccountId, person.EmployeeId }
        );

        var month = await MonthAsync(person.Client, MonthTests.LastMonth.AddDays(20));

        Assert.Equal((MonthTests.LastMonth, MonthStatus.Draft, 9.5m), (month.Month, month.Status, month.Hours));
        Assert.NotNull(month.RowVersion);
        Assert.NotNull(month.StatusChangedAt);
        Assert.Equal([("send", "First"), (null, "Second")], month.Comments.Select(c => (c.Action, c.Content)));
        Assert.All(month.Comments, c => Assert.Equal(person.AccountId, c.AuthorAccountId));
        Assert.All(month.Comments, c => Assert.StartsWith("month.", c.AuthorName));
    }

    [Fact]
    public async Task OnlyOnesOwnMonth()
    {
        using var person = await api.PersonAsync();
        using var other = await api.PersonAsync();
        await other.SaveHoursAsync(8);

        Assert.Equal(0, (await MonthAsync(person.Client, MonthTests.Day)).Hours);
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await api.Client().GetAsync(ApiEndpoints.Months.MineOf(MonthTests.Day), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
