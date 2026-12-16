using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Months;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Months;

/// <summary>
/// POST /api/months/{employeeId}/{month}/return over HTTP, and app.month_return straight: the one who decides returns a
/// sent month with a comment; the person corrects it and sends it again, and the supervisor sees what changed.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ReturnMonthTest(ApiFactory api)
{
    private static Task<HttpResponseMessage> ReturnAsync(
        Person by,
        Person person,
        byte[]? rowVersion,
        string? comment
    ) => by.Client.DecideAsync(ApiEndpoints.Months.ReturnOf(person.EmployeeId, MonthTests.Day), rowVersion, comment);

    private Task<string> ProcedureAsync(Person by, Person person, byte[]? rowVersion, string? comment) =>
        api.DecisionProcedureAsync("app.month_return", by.AccountId, person, rowVersion, comment);

    [Fact]
    public async Task ReturnedCorrectedAndSentAgainTheSupervisorSeesWhatChanged()
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.PersonAsync();
        await api.SuperviseAsync(ada, boss);
        await ada.SaveHoursAsync(8);
        var wrong = await ada.SaveHoursAsync(2, MonthTests.LastMonth);
        var sent = await ada.SendMonthAsync();

        var response = await ReturnAsync(boss, ada, sent.RowVersion, "The 1st was a holiday.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var returned = (await response.Content.ReadFromJsonAsync<MonthActions.Response>(Ct))!;
        Assert.Equal(MonthStatus.Returned, returned.Status);
        Assert.Equal(MonthStatus.Returned, (await ada.MonthAsync()).Status);

        await ada.SaveHoursAsync(0, MonthTests.LastMonth, wrong); // the hours change again
        await ada.SaveHoursAsync(4, MonthTests.Day.AddDays(1));
        var again = await ada.SendMonthAsync();
        var month = (
            await boss.Client.GetFromJsonAsync<GetMonth.Response>(
                ApiEndpoints.Months.OneOf(ada.EmployeeId, MonthTests.Day),
                Ct
            )
        )!;

        Assert.Equal((MonthStatus.Submitted, 12m), (month.Status, month.Hours));
        Assert.Equal(again.RowVersion, month.RowVersion);
        Assert.Equal(
            [(MonthTests.Day, false), (MonthTests.Day.AddDays(1), true)],
            month.Entries.Select(e => (e.Day, e.ChangedSinceReturn))
        );
        Assert.Equal(
            [(MonthAction.Return, "The 1st was a holiday.", boss.AccountId)],
            month.Comments.Select(c => (c.Action, c.Content, c.AuthorAccountId))
        );
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task WithoutACommentIs400InTheApiAndTheProcedure(string? comment)
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.SentAsync(boss);
        var version = (await ada.MonthAsync()).RowVersion;

        var response = await ReturnAsync(boss, ada, version, comment);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("51042#/comment", await ProjectTests.ProblemsAsync(response));
        Assert.Equal("51042#/comment", await ProcedureAsync(boss, ada, version, comment));
        Assert.Equal(MonthStatus.Submitted, (await ada.MonthAsync()).Status);
    }

    [Fact]
    public async Task OwnMonthIs403AndACommentIsCheckedFirstInTheApiAndTheProcedure()
    {
        using var owner = await api.PersonAsync(AccountRole.Owner);
        await owner.SaveHoursAsync(8);
        var sent = await owner.SendMonthAsync();
        var tooLong = new string('x', MonthComment.MaxLength + 1);

        var own = await ReturnAsync(owner, owner, sent.RowVersion, "No.");
        var longAndOwn = await ReturnAsync(owner, owner, sent.RowVersion, tooLong);

        Assert.Equal(HttpStatusCode.Forbidden, own.StatusCode);
        Assert.Equal("51302", await ProjectTests.ProblemsAsync(own));
        Assert.Equal("51302", await ProcedureAsync(owner, owner, sent.RowVersion, "No."));
        Assert.Equal("51044#/comment", await ProjectTests.ProblemsAsync(longAndOwn));
        Assert.Equal("51044#/comment", await ProcedureAsync(owner, owner, sent.RowVersion, tooLong));
    }

    [Fact]
    public async Task OnlyTheCurrentSupervisorAndOnlyASentMonthWithTheVersionAsRead()
    {
        using var former = await api.PersonAsync();
        using var manager = await api.PersonAsync(AccountRole.Manager);
        using var current = await api.PersonAsync();
        using var ada = await api.SentAsync(former);
        var version = (await ada.MonthAsync()).RowVersion;
        await api.SuperviseAsync(ada, current);

        var asFormer = await ReturnAsync(former, ada, version, "No.");
        var asManager = await ReturnAsync(manager, ada, version, "No.");
        (await ReturnAsync(current, ada, version, "No.")).EnsureSuccessStatusCode();
        var again = await ReturnAsync(current, ada, version, "No.");

        Assert.Equal("51403", await ProjectTests.ProblemsAsync(asFormer));
        Assert.Equal("51304", await ProjectTests.ProblemsAsync(asManager));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("51902", await ProjectTests.ProblemsAsync(again));
        Assert.Equal(
            "51902",
            await ProcedureAsync(current, ada, (await ada.MonthAsync()).RowVersion, "Returned is not sent.")
        );
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await api.Client().DecideAsync(ApiEndpoints.Months.ReturnOf(1, MonthTests.Day), null, "No.");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
