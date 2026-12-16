using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Months;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Months;

/// <summary>
/// POST /api/months/{employeeId}/{month}/reopen over HTTP, and app.month_reopen straight: an owner reopens an approved
/// month with a comment, never their own.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ReopenMonthTest(ApiFactory api)
{
    private static Task<HttpResponseMessage> ReopenAsync(
        Person by,
        Person person,
        byte[]? rowVersion,
        string? comment
    ) => by.Client.DecideAsync(ApiEndpoints.Months.ReopenOf(person.EmployeeId, MonthTests.Day), rowVersion, comment);

    private Task<string> ProcedureAsync(Person by, Person person, byte[]? rowVersion, string? comment) =>
        api.DecisionProcedureAsync("app.month_reopen", by.AccountId, person, rowVersion, comment);

    /// <summary>A person whose month the boss approved; the approved version.</summary>
    private async Task<(Person Person, byte[] Version)> ApprovedAsync(Person boss)
    {
        var person = await api.SentAsync(boss);
        var response = await boss.Client.DecideAsync(
            ApiEndpoints.Months.ApproveOf(person.EmployeeId, MonthTests.Day),
            (await person.MonthAsync()).RowVersion
        );
        response.EnsureSuccessStatusCode();
        return (person, (await response.Content.ReadFromJsonAsync<MonthActions.Response>(Ct))!.RowVersion);
    }

    [Fact]
    public async Task AnOwnerReopensAnApprovedMonthAndThePersonSendsItAgain()
    {
        using var boss = await api.PersonAsync();
        using var owner = await api.PersonAsync(AccountRole.Owner);
        var (ada, version) = await ApprovedAsync(boss);
        using var _ = ada;

        var response = await ReopenAsync(owner, ada, version, "Hours on the wrong project.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var reopened = (await response.Content.ReadFromJsonAsync<MonthActions.Response>(Ct))!;
        Assert.Equal(MonthStatus.Returned, reopened.Status);
        var month = await ada.MonthAsync();
        Assert.Equal(MonthStatus.Returned, month.Status);
        Assert.Equal(
            (MonthAction.Reopen, "Hours on the wrong project.", owner.AccountId),
            (month.Comments[^1].Action, month.Comments[^1].Content, month.Comments[^1].AuthorAccountId)
        );
        await ada.SaveHoursAsync(4, MonthTests.Day.AddDays(1));
        Assert.Equal(MonthStatus.Submitted, (await ada.SendMonthAsync()).Status);
    }

    [Fact]
    public async Task OnlyAnOwnerIn403TheApiAndTheProcedure()
    {
        using var boss = await api.PersonAsync(AccountRole.Manager);
        var (ada, version) = await ApprovedAsync(boss);
        using var _ = ada;

        var response = await ReopenAsync(boss, ada, version, "Again.");
        var noComment = await ReopenAsync(boss, ada, version, null); // the capability first, as RequireCapability

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("51300", await ProjectTests.ProblemsAsync(response));
        Assert.Equal("51300", await ProjectTests.ProblemsAsync(noComment));
        Assert.Equal("51300", await ProcedureAsync(boss, ada, version, "Again."));
        Assert.Equal("51300", await ProcedureAsync(boss, ada, version, null));
        Assert.Equal(MonthStatus.Approved, (await ada.MonthAsync()).Status);
    }

    [Fact]
    public async Task NotTheOwnersOwnMonthAndACommentIsRequiredInTheApiAndTheProcedure()
    {
        using var owner = await api.PersonAsync(AccountRole.Owner);
        using var other = await api.PersonAsync(AccountRole.Owner);
        await owner.SaveHoursAsync(8);
        var sent = await owner.SendMonthAsync();
        var approved = await other.Client.DecideAsync(
            ApiEndpoints.Months.ApproveOf(owner.EmployeeId, MonthTests.Day),
            sent.RowVersion
        );
        var version = (await approved.Content.ReadFromJsonAsync<MonthActions.Response>(Ct))!.RowVersion;

        var own = await ReopenAsync(owner, owner, version, "Mine.");
        var noComment = await ReopenAsync(other, owner, version, " ");

        Assert.Equal("51302", await ProjectTests.ProblemsAsync(own));
        Assert.Equal("51302", await ProcedureAsync(owner, owner, version, "Mine."));
        Assert.Equal(HttpStatusCode.BadRequest, noComment.StatusCode);
        Assert.Equal("51042#/comment", await ProjectTests.ProblemsAsync(noComment));
        Assert.Equal("51042#/comment", await ProcedureAsync(other, owner, version, " "));
    }

    [Fact]
    public async Task OnlyAnApprovedMonthWithTheVersionAsRead()
    {
        using var owner = await api.PersonAsync(AccountRole.Owner);
        using var sent = await api.SentAsync();
        using var nobody = await api.PersonAsync();
        var (ada, version) = await ApprovedAsync(owner);
        using var _ = ada;

        var notApproved = await ReopenAsync(owner, sent, (await sent.MonthAsync()).RowVersion, "Why?");
        var noMonth = await ReopenAsync(owner, nobody, null, "Why?");
        (await ReopenAsync(owner, ada, version, "Why?")).EnsureSuccessStatusCode();
        var again = await ReopenAsync(owner, ada, version, "Why?");

        Assert.Equal(HttpStatusCode.Conflict, notApproved.StatusCode);
        Assert.Equal("51902", await ProjectTests.ProblemsAsync(notApproved));
        Assert.Equal("51403", await ProjectTests.ProblemsAsync(noMonth));
        Assert.Equal("51902", await ProjectTests.ProblemsAsync(again));
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await api.Client().DecideAsync(ApiEndpoints.Months.ReopenOf(1, MonthTests.Day), null, "Why?");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
