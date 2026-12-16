using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Hours;
using Punchcard.Api.Features.Months;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Months;

/// <summary>
/// POST /api/months/{employeeId}/{month}/approve over HTTP, and app.month_approve straight: the current supervisor, or
/// an owner for people without one, approves a sent month; nobody else, and never their own.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ApproveMonthTest(ApiFactory api)
{
    private static string Route(Person person) => ApiEndpoints.Months.ApproveOf(person.EmployeeId, MonthTests.Day);

    private static Task<HttpResponseMessage> ApproveAsync(
        Person by,
        Person person,
        byte[]? rowVersion,
        string? comment = null
    ) => by.Client.DecideAsync(Route(person), rowVersion, comment);

    private Task<string> ProcedureAsync(Person by, Person person, byte[]? rowVersion, string? comment = null) =>
        api.DecisionProcedureAsync("app.month_approve", by.AccountId, person, rowVersion, comment);

    [Fact]
    public async Task TheSupervisorApprovesAndTheHoursStayAsTheyAre()
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.PersonAsync();
        await api.SuperviseAsync(ada, boss);
        var cell = await ada.SaveHoursAsync(8);
        var sent = await ada.SendMonthAsync();

        var response = await ApproveAsync(boss, ada, sent.RowVersion, "Thanks.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var approved = (await response.Content.ReadFromJsonAsync<MonthActions.Response>(Ct))!;
        Assert.Equal((MonthTests.LastMonth, MonthStatus.Approved), (approved.Month, approved.Status));
        var month = await ada.MonthAsync();
        Assert.Equal(MonthStatus.Approved, month.Status);
        Assert.Equal(approved.RowVersion, month.RowVersion);
        var comment = Assert.Single(month.Comments);
        Assert.Equal(
            (MonthAction.Approve, "Thanks.", boss.AccountId),
            (comment.Action, comment.Content, comment.AuthorAccountId)
        );
        var save = await ada.Client.PutAsJsonAsync(
            ApiEndpoints.Hours.WeekOf(MonthTests.Day),
            new SaveWeek.Request([new SaveWeek.CellInput(ada.Code, MonthTests.Day, 6, null, cell)]),
            Ct
        );
        Assert.Equal("51901#/cells/0", await ProjectTests.ProblemsAsync(save));
    }

    [Fact]
    public async Task NobodyApprovesTheirOwnMonthInTheApiAndTheProcedure()
    {
        using var owner = await api.PersonAsync(AccountRole.Owner);
        await owner.SaveHoursAsync(8);
        var sent = await owner.SendMonthAsync();

        var response = await ApproveAsync(owner, owner, sent.RowVersion);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("51302", await ProjectTests.ProblemsAsync(response));
        Assert.Equal("51302", await ProcedureAsync(owner, owner, sent.RowVersion));
        Assert.Equal(MonthStatus.Submitted, (await owner.MonthAsync()).Status);
    }

    [Fact]
    public async Task AnotherOwnerApprovesTheMonthOfAnOwnerWithoutASupervisor()
    {
        using var owner = await api.PersonAsync(AccountRole.Owner);
        using var other = await api.PersonAsync(AccountRole.Owner);
        await owner.SaveHoursAsync(8);
        var sent = await owner.SendMonthAsync();

        var response = await ApproveAsync(other, owner, sent.RowVersion);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(MonthStatus.Approved, (await owner.MonthAsync()).Status);
    }

    [Fact]
    public async Task OnlyTheCurrentSupervisorDecides()
    {
        using var former = await api.PersonAsync();
        using var formerManager = await api.PersonAsync(AccountRole.Manager);
        using var current = await api.PersonAsync();
        using var owner = await api.PersonAsync(AccountRole.Owner);
        using var ada = await api.SentAsync(former);
        var version = (await ada.MonthAsync()).RowVersion;
        await api.SuperviseAsync(ada, formerManager);
        await api.SuperviseAsync(ada, current);

        var asFormer = await ApproveAsync(former, ada, version);
        var asManager = await ApproveAsync(formerManager, ada, version);
        var asOwner = await ApproveAsync(owner, ada, version); // ada has a supervisor

        Assert.Equal(HttpStatusCode.NotFound, asFormer.StatusCode);
        Assert.Equal("51403", await ProjectTests.ProblemsAsync(asFormer)); // no longer sees it
        Assert.Equal(HttpStatusCode.Forbidden, asManager.StatusCode);
        Assert.Equal("51304", await ProjectTests.ProblemsAsync(asManager)); // sees every month, decides none
        Assert.Equal("51304", await ProjectTests.ProblemsAsync(asOwner));
        Assert.Equal("51403", await ProcedureAsync(former, ada, version));
        Assert.Equal("51304", await ProcedureAsync(formerManager, ada, version));
        Assert.Equal(HttpStatusCode.OK, (await ApproveAsync(current, ada, version)).StatusCode);
    }

    [Fact]
    public async Task APersonWithoutASupervisorIsDecidedByAnOwnerOnly()
    {
        using var manager = await api.PersonAsync(AccountRole.Manager);
        using var owner = await api.PersonAsync(AccountRole.Owner);
        using var ada = await api.SentAsync();
        var version = (await ada.MonthAsync()).RowVersion;

        var asManager = await ApproveAsync(manager, ada, version);
        var asOwner = await ApproveAsync(owner, ada, version);

        Assert.Equal("51304", await ProjectTests.ProblemsAsync(asManager));
        Assert.Equal(HttpStatusCode.OK, asOwner.StatusCode);
    }

    [Fact]
    public async Task OnlyASentMonthWithTheVersionAsRead()
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.PersonAsync();
        await api.SuperviseAsync(ada, boss);
        await ada.SaveHoursAsync(8);
        var draft = (await ada.MonthAsync()).RowVersion;

        var notSent = await ApproveAsync(boss, ada, draft);
        var first = await ada.SendMonthAsync();
        (
            await ada.Client.PostAsJsonAsync(
                ApiEndpoints.Months.TakeBackOf(MonthTests.Day),
                new MonthActions.Request(first.RowVersion),
                Ct
            )
        ).EnsureSuccessStatusCode();
        var second = await ada.SendMonthAsync();
        var old = await ApproveAsync(boss, ada, first.RowVersion); // taken back and sent again since
        (await ApproveAsync(boss, ada, second.RowVersion)).EnsureSuccessStatusCode();
        var again = await ApproveAsync(boss, ada, second.RowVersion);

        Assert.Equal(HttpStatusCode.Conflict, notSent.StatusCode);
        Assert.Equal("51902", await ProjectTests.ProblemsAsync(notSent));
        Assert.Equal("51902", await ProjectTests.ProblemsAsync(old));
        Assert.Equal("51902", await ProjectTests.ProblemsAsync(again));
    }

    [Fact]
    public async Task AMonthWithoutHoursOrAPersonThatDoesNotExistIs404()
    {
        using var owner = await api.PersonAsync(AccountRole.Owner);
        using var ada = await api.PersonAsync();

        var noMonth = await ApproveAsync(owner, ada, null);
        var noPerson = await owner.Client.DecideAsync(
            ApiEndpoints.Months.ApproveOf(long.MaxValue, MonthTests.Day),
            null
        );

        Assert.Equal("51403", await ProjectTests.ProblemsAsync(noMonth));
        Assert.Equal("51403", await ProjectTests.ProblemsAsync(noPerson));
    }

    [Fact]
    public async Task ATooLongCommentIs400InTheApiAndTheProcedure()
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.SentAsync(boss);
        var version = (await ada.MonthAsync()).RowVersion;
        var tooLong = new string('x', MonthComment.MaxLength + 1);

        var response = await ApproveAsync(boss, ada, version, tooLong);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("51044#/comment", await ProjectTests.ProblemsAsync(response));
        Assert.Equal("51044#/comment", await ProcedureAsync(boss, ada, version, tooLong));
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await api.Client().DecideAsync(ApiEndpoints.Months.ApproveOf(1, MonthTests.Day), null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
