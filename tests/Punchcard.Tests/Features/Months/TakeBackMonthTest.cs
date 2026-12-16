using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Months;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Months;

/// <summary>
/// POST /api/my/months/{month}/take-back over HTTP, and app.month_take_back straight: a person takes back a sent month,
/// and its hours change again.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class TakeBackMonthTest(ApiFactory api)
{
    private static Task<HttpResponseMessage> TakeBackAsync(Person person, byte[]? rowVersion, string? comment = null) =>
        person.Client.PostAsJsonAsync(
            ApiEndpoints.Months.TakeBackOf(MonthTests.Day),
            new MonthActions.Request(rowVersion, comment),
            Ct
        );

    [Fact]
    public async Task TakenBackWithACommentAndItsHoursChangeAgain()
    {
        using var person = await api.PersonAsync();
        var cell = await person.SaveHoursAsync(8);
        var sent = await person.SendMonthAsync();

        var response = await TakeBackAsync(person, sent.RowVersion, "Forgot Friday.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var back = (await response.Content.ReadFromJsonAsync<MonthActions.Response>(Ct))!;
        Assert.Equal((MonthTests.LastMonth, MonthStatus.Draft), (back.Month, back.Status));
        var month = await person.MonthAsync();
        Assert.Equal(MonthStatus.Draft, month.Status);
        Assert.Equal(back.RowVersion, month.RowVersion);
        Assert.Equal([(MonthAction.TakeBack, "Forgot Friday.")], month.Comments.Select(c => (c.Action, c.Content)));
        await person.SaveHoursAsync(6, rowVersion: cell);
        Assert.Equal(6m, (await person.MonthAsync()).Hours);
    }

    [Fact]
    public async Task OnlyASentMonthAndOnlyWithTheVersionAsRead()
    {
        using var person = await api.PersonAsync();
        await person.SaveHoursAsync(8);
        var draft = (await person.MonthAsync()).RowVersion;

        var notSent = await TakeBackAsync(person, draft);
        var sent = await person.SendMonthAsync();
        var old = await TakeBackAsync(person, draft);
        (await TakeBackAsync(person, sent.RowVersion)).EnsureSuccessStatusCode();
        var again = await TakeBackAsync(person, sent.RowVersion);

        Assert.Equal(HttpStatusCode.Conflict, notSent.StatusCode);
        Assert.Equal("51902", await ProjectTests.ProblemsAsync(notSent));
        Assert.Equal("51902", await ProjectTests.ProblemsAsync(old));
        Assert.Equal("51902", await ProjectTests.ProblemsAsync(again));
    }

    [Fact]
    public async Task ATooLongCommentIs400InTheApiAndTheProcedure()
    {
        using var person = await api.PersonAsync();
        await person.SaveHoursAsync(8);
        var sent = await person.SendMonthAsync();
        var tooLong = new string('x', MonthComment.MaxLength + 1);

        var response = await TakeBackAsync(person, sent.RowVersion, tooLong);
        var procedure = await api.ProcedureAsync(
            "app.month_take_back",
            person.AccountId,
            new
            {
                month = MonthTests.LastMonth.ToDateTime(TimeOnly.MinValue),
                row_version = sent.RowVersion,
                comment = tooLong,
            }
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("51044#/comment", await ProjectTests.ProblemsAsync(response));
        Assert.Equal("51044#/comment", procedure);
        Assert.Equal(MonthStatus.Submitted, (await person.MonthAsync()).Status);
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await api.Client()
            .PostAsJsonAsync(ApiEndpoints.Months.TakeBackOf(MonthTests.Day), new MonthActions.Request(null), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
