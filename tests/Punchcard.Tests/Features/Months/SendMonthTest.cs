using System.Net;
using Dapper;
using Microsoft.Data.SqlClient;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Hours;
using Punchcard.Api.Features.Months;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Months;

/// <summary>
/// POST /api/my/months/{month}/send over HTTP, and app.month_send straight: a person sends a month with hours from its
/// last day on; its hours then stay as they are.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class SendMonthTest(ApiFactory api)
{
    private static readonly DateOnly NextMonth = MonthTests.LastMonth.AddMonths(2);

    private static Task<HttpResponseMessage> SendAsync(
        Person person,
        byte[]? rowVersion,
        string? comment = null,
        DateOnly? month = null
    ) =>
        person.Client.PostAsJsonAsync(
            ApiEndpoints.Months.SendOf(month ?? MonthTests.Day),
            new MonthActions.Request(rowVersion, comment),
            Ct
        );

    private Task<string> ProcedureAsync(Person person, DateOnly month, byte[]? rowVersion, string? comment = null) =>
        api.ProcedureAsync(
            "app.month_send",
            person.AccountId,
            new
            {
                month = month.ToDateTime(TimeOnly.MinValue),
                row_version = rowVersion,
                comment,
            }
        );

    [Fact]
    public async Task SentWithACommentAndItsHoursNoLongerChange()
    {
        using var person = await api.PersonAsync();
        var cell = await person.SaveHoursAsync(8);
        var read = await person.MonthAsync();

        var response = await SendAsync(person, read.RowVersion, "  All of October.  ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var sent = (await response.Content.ReadFromJsonAsync<MonthActions.Response>(Ct))!;
        Assert.Equal((MonthTests.LastMonth, MonthStatus.Submitted), (sent.Month, sent.Status));
        Assert.NotEqual(read.RowVersion, sent.RowVersion);
        var month = await person.MonthAsync();
        Assert.Equal(MonthStatus.Submitted, month.Status);
        Assert.Equal(sent.RowVersion, month.RowVersion);
        var comment = Assert.Single(month.Comments);
        Assert.Equal(
            (MonthAction.Send, "All of October.", person.AccountId),
            (comment.Action, comment.Content, comment.AuthorAccountId)
        );

        var save = await person.Client.PutAsJsonAsync(
            ApiEndpoints.Hours.WeekOf(MonthTests.Day),
            new SaveWeek.Request([new SaveWeek.CellInput(person.Code, MonthTests.Day, 0, null, cell)]),
            Ct
        );
        Assert.Equal(HttpStatusCode.Conflict, save.StatusCode);
        Assert.Equal("51901#/cells/0", await ProjectTests.ProblemsAsync(save));
        Assert.Equal(
            person.AccountId,
            await api.QuerySingleAsync<long>(
                """
                SELECT TOP (1) l.changed_by FROM audit.change_log AS l JOIN app.months AS m ON m.id = l.row_id
                WHERE l.table_name = 'app.months' AND m.employee_id = @employeeId ORDER BY l.id DESC
                """,
                new { person.EmployeeId }
            )
        );
    }

    [Fact]
    public async Task WithoutACommentNoCommentIsWritten()
    {
        using var person = await api.PersonAsync();
        await person.SaveHoursAsync(8);

        var response = await SendAsync(person, (await person.MonthAsync()).RowVersion, "   ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await person.MonthAsync()).Comments);
    }

    [Fact]
    public async Task TheSameSendAgainAndAnOldVersionAre409()
    {
        using var person = await api.PersonAsync();
        await person.SaveHoursAsync(8);
        var read = await person.MonthAsync();
        (await SendAsync(person, read.RowVersion)).EnsureSuccessStatusCode();

        var again = await SendAsync(person, read.RowVersion);
        var current = await SendAsync(person, (await person.MonthAsync()).RowVersion);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("51902", await ProjectTests.ProblemsAsync(again));
        Assert.Equal("51902", await ProjectTests.ProblemsAsync(current)); // submitted does not go to submitted
        Assert.Equal("51902", await ProcedureAsync(person, MonthTests.LastMonth, read.RowVersion));
    }

    [Fact]
    public async Task AVersionTheMonthDoesNotHaveIs409()
    {
        using var person = await api.PersonAsync();
        await person.SaveHoursAsync(8);

        var none = await SendAsync(person, null);
        var other = await SendAsync(person, [0, 0, 0, 0, 0, 0, 0, 1]);

        Assert.Equal("51902", await ProjectTests.ProblemsAsync(none));
        Assert.Equal("51902", await ProjectTests.ProblemsAsync(other));
        Assert.Equal(MonthStatus.Draft, (await person.MonthAsync()).Status);
    }

    [Fact]
    public async Task BeforeItsLastDayAndATooLongCommentAre400InTheApiAndTheProcedure()
    {
        using var person = await api.PersonAsync();
        var tooLong = new string('x', MonthComment.MaxLength + 1);

        var early = await SendAsync(person, null, month: NextMonth);
        var both = await SendAsync(person, null, tooLong, NextMonth);
        var longOnly = await SendAsync(person, null, tooLong);

        Assert.Equal(HttpStatusCode.BadRequest, early.StatusCode);
        Assert.Equal("51040", await ProjectTests.ProblemsAsync(early));
        Assert.Equal("51040 51044#/comment", await ProjectTests.ProblemsAsync(both));
        Assert.Equal("51044#/comment", await ProjectTests.ProblemsAsync(longOnly));
        Assert.Equal("51040", await ProcedureAsync(person, NextMonth, null));
        Assert.Equal("51040 51044#/comment", await ProcedureAsync(person, NextMonth, null, tooLong));
        Assert.Equal("51044#/comment", await ProcedureAsync(person, MonthTests.LastMonth, null, tooLong));
    }

    [Fact]
    public async Task AMonthWithoutHoursIsNotSent()
    {
        using var person = await api.PersonAsync();

        var noRow = await SendAsync(person, null);
        var cell = await person.SaveHoursAsync(8);
        await person.SaveHoursAsync(0, rowVersion: cell);
        var cleared = await SendAsync(person, (await person.MonthAsync()).RowVersion);

        Assert.Equal(HttpStatusCode.BadRequest, noRow.StatusCode);
        Assert.Equal("51041", await ProjectTests.ProblemsAsync(noRow));
        Assert.Equal("51041", await ProjectTests.ProblemsAsync(cleared));
    }

    [Fact]
    public async Task AReturnedMonthIsSentAgain()
    {
        using var person = await api.PersonAsync();
        await person.SaveHoursAsync(8);
        await api.ExecuteSqlAsync(
            "UPDATE app.months SET status = 'returned' WHERE employee_id = @employeeId",
            new { person.EmployeeId }
        );

        var response = await SendAsync(person, (await person.MonthAsync()).RowVersion);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(MonthStatus.Submitted, (await person.MonthAsync()).Status);
    }

    [Fact]
    public async Task WithoutUserTheProcedureRefuses()
    {
        var error = await api.ProcedureAsync(
            "app.month_send",
            0,
            new { month = MonthTests.LastMonth.ToDateTime(TimeOnly.MinValue) }
        );

        Assert.Equal("51404", error); // an account without an employee
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await api.Client()
            .PostAsJsonAsync(ApiEndpoints.Months.SendOf(MonthTests.Day), new MonthActions.Request(null), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ASaveWaitsForASendOfTheSameMonthAndIsThenRefused()
    {
        using var person = await api.PersonAsync();
        var cell = await person.SaveHoursAsync(8);
        var version = (await person.MonthAsync()).RowVersion;

        await using var db = new SqlConnection(api.ConnectionString);
        await db.OpenAsync(Ct);
        await using var transaction = await db.BeginTransactionAsync(Ct);
        await db.ExecuteAsync(
            "EXEC app.month_send @user_id = @accountId, @month = @month, @row_version = @version",
            new
            {
                person.AccountId,
                month = MonthTests.LastMonth.ToDateTime(TimeOnly.MinValue),
                version,
            },
            transaction
        );

        var save = person.Client.PutAsJsonAsync(
            ApiEndpoints.Hours.WeekOf(MonthTests.Day),
            new SaveWeek.Request([new SaveWeek.CellInput(person.Code, MonthTests.Day, 6, null, cell)]),
            Ct
        );
        await Task.Delay(500, Ct);
        Assert.False(save.IsCompleted); // it waits for the month row
        await transaction.CommitAsync(Ct);

        var saved = await save;
        Assert.Equal(HttpStatusCode.Conflict, saved.StatusCode);
        Assert.Equal("51901#/cells/0", await ProjectTests.ProblemsAsync(saved));
        Assert.Equal(8m, (await person.MonthAsync()).Hours);
    }

    [Fact]
    public async Task TheWeekGivesTheVersionToSendItsMonthWith()
    {
        using var person = await api.PersonAsync();
        var empty = await person.Client.GetFromJsonAsync<GetWeek.Response>(
            ApiEndpoints.Hours.WeekOf(MonthTests.Day),
            Ct
        );
        await person.SaveHoursAsync(8);
        var week = (
            await person.Client.GetFromJsonAsync<GetWeek.Response>(ApiEndpoints.Hours.WeekOf(MonthTests.Day), Ct)
        )!;

        var month = Assert.Single(week.Months);
        Assert.Equal((await person.MonthAsync()).RowVersion, month.RowVersion);
        var response = await SendAsync(person, month.RowVersion);

        Assert.Null(Assert.Single(empty!.Months).RowVersion);
        Assert.Equal((MonthTests.LastMonth, MonthStatus.Draft), (month.First, month.Status));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
