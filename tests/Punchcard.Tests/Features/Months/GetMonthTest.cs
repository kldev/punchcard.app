using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Months;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Months;

/// <summary>GET /api/months/{employeeId}/{month}: a person's month as the one who decides about it reads it.</summary>
[Collection(ApiCollection.Name)]
public sealed class GetMonthTest(ApiFactory api)
{
    private static Task<HttpResponseMessage> GetAsync(HttpClient client, Person person, DateOnly? month = null) =>
        client.GetAsync(ApiEndpoints.Months.OneOf(person.EmployeeId, month ?? MonthTests.Day), Ct);

    private static async Task<GetMonth.Response> MonthAsync(HttpClient client, Person person)
    {
        var response = await GetAsync(client, person);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<GetMonth.Response>(Ct))!;
    }

    [Fact]
    public async Task TheSupervisorReadsTheHoursByProjectAndDayAndTheComments()
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.PersonAsync();
        await api.SuperviseAsync(ada, boss);
        await ada.SaveHoursAsync(8);
        await ada.SaveHoursAsync(1.5m, MonthTests.LastMonth);
        (
            await ada.Client.PostAsJsonAsync(
                ApiEndpoints.Months.SendOf(MonthTests.Day),
                new MonthActions.Request((await ada.MonthAsync()).RowVersion, "Done."),
                Ct
            )
        ).EnsureSuccessStatusCode();

        var month = await MonthAsync(boss.Client, ada);

        Assert.Equal(
            (ada.EmployeeId, MonthTests.LastMonth, MonthStatus.Submitted, 9.5m, (DateTime?)null),
            (month.EmployeeId, month.Month, month.Status, month.Hours, month.ReturnedAt)
        );
        Assert.Equal((await ada.MonthAsync()).RowVersion, month.RowVersion);
        Assert.Equal([new GetMonth.Project(ada.Code, "Months", 9.5m)], month.Projects);
        Assert.Equal(
            [(MonthTests.LastMonth, 1.5m, false), (MonthTests.Day, 8m, false)],
            month.Entries.Select(e => (e.Day, e.Hours, e.ChangedSinceReturn))
        );
        Assert.Equal([(MonthAction.Send, "Done.")], month.Comments.Select(c => (c.Action, c.Content)));
    }

    [Fact]
    public async Task AfterAReturnOnlyTheEntriesSavedSinceThenAreMarked()
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.PersonAsync();
        await api.SuperviseAsync(ada, boss);
        await ada.SaveHoursAsync(8);
        var changed = await ada.SaveHoursAsync(2, MonthTests.LastMonth);
        await ada.SendMonthAsync();
        await api.ExecuteSqlAsync(
            "UPDATE app.months SET status = 'returned', returned_at = SYSUTCDATETIME() WHERE employee_id = @employeeId",
            new { ada.EmployeeId }
        ); // the decision itself comes with app.month_return
        await Task.Delay(10, Ct);

        await ada.SaveHoursAsync(3, MonthTests.LastMonth, changed);
        await ada.SendMonthAsync();
        var month = await MonthAsync(boss.Client, ada);

        Assert.NotNull(month.ReturnedAt);
        Assert.Equal(
            [(MonthTests.LastMonth, 3m, true), (MonthTests.Day, 8m, false)],
            month.Entries.Select(e => (e.Day, e.Hours, e.ChangedSinceReturn))
        );
    }

    [Fact]
    public async Task ThePersonAManagerAndAnOwnerReadItToo()
    {
        using var ada = await api.SentAsync();
        using var manager = await api.PersonAsync(AccountRole.Manager);
        using var owner = await api.PersonAsync(AccountRole.Owner);

        foreach (var client in new[] { ada.Client, manager.Client, owner.Client })
            Assert.Equal(8m, (await MonthAsync(client, ada)).Hours);
    }

    [Fact]
    public async Task ToAnybodyElseTheMonthDoesNotExist()
    {
        using var former = await api.PersonAsync();
        using var current = await api.PersonAsync();
        using var ada = await api.SentAsync(former);
        using var stranger = await api.PersonAsync();
        await api.SuperviseAsync(ada, current);

        var asFormer = await GetAsync(former.Client, ada);
        var asStranger = await GetAsync(stranger.Client, ada);
        var noHours = await GetAsync(current.Client, ada, MonthTests.LastMonth.AddMonths(-1));
        var noPerson = await current.Client.GetAsync(ApiEndpoints.Months.OneOf(long.MaxValue, MonthTests.Day), Ct);

        Assert.Equal(HttpStatusCode.NotFound, asFormer.StatusCode);
        Assert.Equal("51403", await ProjectTests.ProblemsAsync(asFormer));
        Assert.Equal("51403", await ProjectTests.ProblemsAsync(asStranger));
        Assert.Equal("51403", await ProjectTests.ProblemsAsync(noHours));
        Assert.Equal("51403", await ProjectTests.ProblemsAsync(noPerson));
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(current.Client, ada)).StatusCode);
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await api.Client().GetAsync(ApiEndpoints.Months.OneOf(1, MonthTests.Day), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DaysAbove12HoursAreMarkedInTheMonthAndTheList()
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.PersonAsync();
        await api.SuperviseAsync(ada, boss);
        await ada.SaveHoursAsync(13, MonthTests.Day);
        await ada.SaveHoursAsync(12, MonthTests.Day.AddDays(1)); // 12 is not above 12
        await ada.SendMonthAsync();

        var month = await MonthAsync(boss.Client, ada);
        var listed = (
            await boss.Client.GetFromJsonAsync<SliceResponse<ListMonths.Response>>(ApiEndpoints.Months.List, Ct)
        )!.Content.Single(m => m.EmployeeId == ada.EmployeeId);

        Assert.Equal([new GetMonth.LongDay(MonthTests.Day, 13)], month.LongDays);
        Assert.Equal(1, listed.LongDays);
    }
}
