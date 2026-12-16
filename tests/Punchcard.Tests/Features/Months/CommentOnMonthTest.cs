using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Months;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Months;

/// <summary>A comment on a month without an action: on one's own month, or on a month one may read.</summary>
[Collection(ApiCollection.Name)]
public sealed class CommentOnMonthTest(ApiFactory api)
{
    private static Task<HttpResponseMessage> CommentAsync(Person author, Person on, string? comment) =>
        author.Client.PostAsJsonAsync(
            ApiEndpoints.Months.CommentsOf(on.EmployeeId, MonthTests.Day),
            new CommentOnMonth.Request(comment),
            Ct
        );

    private static Task<HttpResponseMessage> CommentOnMineAsync(
        Person author,
        string? comment,
        DateOnly? month = null
    ) =>
        author.Client.PostAsJsonAsync(
            ApiEndpoints.Months.MyCommentsOf(month ?? MonthTests.Day),
            new CommentOnMonth.Request(comment),
            Ct
        );

    [Fact]
    public async Task TheSupervisorAsksThePersonAnswersAndTheMonthStaysAsItWas()
    {
        using var boss = await api.PersonAsync();
        using var ada = await api.SentAsync(boss);
        var before = await ada.MonthAsync();

        var question = await CommentAsync(boss, ada, "  Czy 15. to na pewno PRJ-01?  ");
        var answer = await CommentOnMineAsync(ada, "Tak, wdrożenie.");

        Assert.Equal(HttpStatusCode.Created, question.StatusCode);
        Assert.Equal(HttpStatusCode.Created, answer.StatusCode);
        Assert.True((await question.Content.ReadFromJsonAsync<CommentOnMonth.Response>(Ct))!.Id > 0);
        var month = await ada.MonthAsync();
        Assert.Equal(MonthStatus.Submitted, month.Status);
        Assert.Equal(before.RowVersion, month.RowVersion);
        Assert.Equal(
            [(boss.AccountId, (string?)null, "Czy 15. to na pewno PRJ-01?"), (ada.AccountId, null, "Tak, wdrożenie.")],
            month.Comments.TakeLast(2).Select(c => (c.AuthorAccountId, c.Action, c.Content))
        );
    }

    [Fact]
    public async Task InAnyStatusAndByWhoeverMayReadTheMonth()
    {
        using var ada = await api.PersonAsync();
        using var manager = await api.PersonAsync(AccountRole.Manager);
        using var stranger = await api.PersonAsync();
        await ada.SaveHoursAsync(8); // a draft

        var own = await CommentOnMineAsync(ada, "Notatka dla siebie.");
        var ownThroughThePerson = await CommentAsync(ada, ada, "Też moja.");
        var byManager = await CommentAsync(manager, ada, "Widzę.");
        var byStranger = await CommentAsync(stranger, ada, "Nie powinienem.");

        Assert.Equal(HttpStatusCode.Created, own.StatusCode);
        Assert.Equal(HttpStatusCode.Created, ownThroughThePerson.StatusCode);
        Assert.Equal(HttpStatusCode.Created, byManager.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, byStranger.StatusCode);
        Assert.Equal("51403", await ProjectTests.ProblemsAsync(byStranger));
        Assert.Equal(MonthStatus.Draft, (await ada.MonthAsync()).Status);
    }

    [Fact]
    public async Task AMonthWithoutEntriesDoesNotExist()
    {
        using var ada = await api.PersonAsync();

        var response = await CommentOnMineAsync(ada, "Pusto.", MonthTests.Day.AddMonths(-6));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("51403", await ProjectTests.ProblemsAsync(response));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("x2001")]
    public async Task ACommentHas1To2000Characters(string? comment)
    {
        using var ada = await api.PersonAsync();
        await ada.SaveHoursAsync(8);
        var text = comment == "x2001" ? new string('x', 2001) : comment;

        var response = await CommentOnMineAsync(ada, text);
        var procedure = await api.ProcedureAsync(
            "app.month_comment_add",
            ada.AccountId,
            new { month = MonthTests.Day, comment = text }
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("51044#/comment", await ProjectTests.ProblemsAsync(response));
        Assert.Equal("51044#/comment", procedure);
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await api.Client()
            .PostAsJsonAsync(ApiEndpoints.Months.MyCommentsOf(MonthTests.Day), new CommentOnMonth.Request("x"), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
