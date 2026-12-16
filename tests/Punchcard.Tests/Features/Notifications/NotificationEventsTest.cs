using Punchcard.Api.Common;
using Punchcard.Api.Features.Assignments;
using Punchcard.Api.Features.Months;
using Punchcard.Api.Security;
using Punchcard.Tests.Features.Months;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Notifications;

/// <summary>
/// Who is told what (docs/domain-library.md, Notifications): the procedures of months and assignments write
/// app.notifications in their own transaction, to an account, never to the one who acted.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class NotificationEventsTest(ApiFactory api)
{
    private sealed record Row(string Kind, string Title, string? Detail, string Link, long CreatedBy);

    /// <summary>The notifications of the account of one kind (a new test person is told of their first assignment).</summary>
    private Task<Row[]> OfAsync(long accountId, string kind = "month") =>
        api.QueryAsync<Row>(
            """
            SELECT kind AS Kind, title AS Title, detail AS Detail, link AS Link, created_by AS CreatedBy
            FROM app.notifications WHERE account_id = @accountId AND kind = @kind ORDER BY id
            """,
            new { accountId, kind }
        );

    private static string MonthName =>
        MonthTests.LastMonth.ToString("MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-US"));

    private Task<string> NameAsync(Person person) =>
        api.QuerySingleAsync<string>("SELECT name FROM app.employees WHERE id = @id", new { id = person.EmployeeId });

    [Fact]
    public async Task ASentMonthGoesToTheSupervisorADecisionBackToThePerson()
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.SentAsync(boss);
        var name = await NameAsync(ada);

        Assert.Equal(
            [new Row("month", $"{name} sent {MonthName}", null, "/approvals", ada.AccountId)],
            await OfAsync(boss.AccountId)
        );
        Assert.Empty(await OfAsync(ada.AccountId)); // nobody is told of their own action

        var month = await boss.Client.GetFromJsonAsync<GetMonth.Response>(
            ApiEndpoints.Months.OneOf(ada.EmployeeId, MonthTests.Day),
            Ct
        );
        var returned = await boss.Client.DecideAsync(
            ApiEndpoints.Months.ReturnOf(ada.EmployeeId, MonthTests.Day),
            month!.RowVersion,
            "Check the 15th."
        );
        returned.EnsureSuccessStatusCode();
        var bossName = await NameAsync(boss);

        var told = Assert.Single(await OfAsync(ada.AccountId));
        Assert.Equal(
            new Row(
                "month",
                $"{bossName} returned your {MonthName}",
                "Check the 15th.",
                $"/months?month={MonthTests.LastMonth:yyyy-MM}",
                boss.AccountId
            ),
            told
        );

        await ada.SendMonthAsync();
        Assert.Equal($"{name} sent {MonthName} again", (await OfAsync(boss.AccountId))[^1].Title);
    }

    [Fact]
    public async Task WithoutASupervisorTheOwnersAreTold()
    {
        using var owner = await api.PersonAsync(AccountRole.Owner);
        using var ada = await api.SentAsync(); // nobody supervises them

        Assert.Single(await OfAsync(owner.AccountId), n => n.CreatedBy == ada.AccountId && n.Link == "/approvals");
    }

    [Fact]
    public async Task ACommentGoesToTheOtherSideATakeBackToNobody()
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.SentAsync(boss);
        var before = (await OfAsync(boss.AccountId)).Length;

        (
            await ada.Client.PostAsJsonAsync(
                ApiEndpoints.Months.MyCommentsOf(MonthTests.Day),
                new CommentOnMonth.Request("Is it fine?"),
                Ct
            )
        ).EnsureSuccessStatusCode();
        (
            await boss.Client.PostAsJsonAsync(
                ApiEndpoints.Months.CommentsOf(ada.EmployeeId, MonthTests.Day),
                new CommentOnMonth.Request("Yes."),
                Ct
            )
        ).EnsureSuccessStatusCode();
        var mine = await ada.MonthAsync();
        (
            await ada.Client.PostAsJsonAsync(
                ApiEndpoints.Months.TakeBackOf(MonthTests.Day),
                new MonthActions.Request(mine.RowVersion),
                Ct
            )
        ).EnsureSuccessStatusCode();

        var toBoss = await OfAsync(boss.AccountId);
        Assert.Equal(before + 1, toBoss.Length);
        Assert.Equal("Is it fine?", toBoss[^1].Detail);
        Assert.Equal("Yes.", Assert.Single(await OfAsync(ada.AccountId)).Detail);
    }

    [Fact]
    public async Task AnAssignmentMadeByAManagerGoesToThePerson()
    {
        using var manager = await api.PersonAsync(AccountRole.Manager);
        using var ada = await api.PersonAsync();

        var created = await manager.Client.PostAsJsonAsync(
            ApiEndpoints.Assignments.Create,
            new CreateAssignment.Request(ada.EmployeeId, manager.Code, MonthTests.LastMonth, null),
            Ct
        );
        created.EnsureSuccessStatusCode();

        var told = Assert.Single(await OfAsync(ada.AccountId, "assignment"), n => n.CreatedBy == manager.AccountId);
        Assert.Equal(("assignment", "/week", manager.AccountId), (told.Kind, told.Link, told.CreatedBy));
        Assert.StartsWith($"You are on {manager.Code} ", told.Title);
        Assert.EndsWith(" - open end", told.Detail);
    }
}
