using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Assignments;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Features.Employees;
using Punchcard.Api.Features.Hours;
using Punchcard.Api.Features.Months;
using Punchcard.Tests.Features.Months;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Auth;

/// <summary>
/// Somebody leaves in the middle of a month: after it ends, an owner acts as them, fills in their hours up to their last
/// day and sends the month; their supervisor approves it; the audit shows the owner.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ActAsScenarioTest(ApiFactory api)
{
    [Fact]
    public async Task AnOwnerClosesTheMonthOfSomebodyWhoLeft()
    {
        var lastDay = MonthTests.LastMonth.AddDays(14);
        using var boss = await api.PersonAsync();
        using var ada = await api.PersonAsync();
        using var owner = await api.PersonAsync(AccountRole.Owner);
        await api.SuperviseAsync(ada, boss);
        var assignmentId = await api.QuerySingleAsync<long>(
            "SELECT id FROM app.assignments WHERE employee_id = @employeeId",
            new { ada.EmployeeId }
        );
        await api.CallAsync(new AssignmentDatesChange(assignmentId, MonthTests.LastMonth, lastDay));
        await api.CallAsync(new EmployeeEmploymentChange(ada.EmployeeId, TestAccounts.EmployedFrom, lastDay));

        Assert.Equal(HttpStatusCode.Unauthorized, (await ada.Client.GetAsync(ApiEndpoints.Auth.Me, Ct)).StatusCode);

        (
            await owner.Client.PostAsJsonAsync(ApiEndpoints.Auth.ActAs, new ActAs.Request(ada.AccountId), Ct)
        ).EnsureSuccessStatusCode();
        var asAda = new Person(owner.Client, ada.AccountId, ada.EmployeeId, ada.Code); // the owner's client, as Ada
        await asAda.SaveHoursAsync(8, MonthTests.LastMonth.AddDays(2));
        await asAda.SaveHoursAsync(6, lastDay);
        var afterLastDay = await owner.Client.PutAsJsonAsync(
            ApiEndpoints.Hours.WeekOf(lastDay.AddDays(1)),
            new SaveWeek.Request([new SaveWeek.CellInput(ada.Code, lastDay.AddDays(1), 8)]),
            Ct
        );
        var sent = await asAda.SendMonthAsync();
        (await owner.Client.DeleteAsync(ApiEndpoints.Auth.ActAs, Ct)).EnsureSuccessStatusCode();

        var approved = await boss.Client.DecideAsync(
            ApiEndpoints.Months.ApproveOf(ada.EmployeeId, MonthTests.Day),
            sent.RowVersion
        );

        Assert.Equal("51005#/cells/0 51009#/cells/0/day", await ProjectTests.ProblemsAsync(afterLastDay));
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        var month = (
            await boss.Client.GetFromJsonAsync<GetMonth.Response>(
                ApiEndpoints.Months.OneOf(ada.EmployeeId, MonthTests.Day),
                Ct
            )
        )!;
        Assert.Equal((MonthStatus.Approved, 14m), (month.Status, month.Hours));
        Assert.Equal(
            [(ada.AccountId, (long?)owner.AccountId), (ada.AccountId, owner.AccountId)],
            await api.QueryAsync<(long, long?)>(
                """
                SELECT changed_by, acted_by FROM audit.change_log
                WHERE table_name = 'app.hours_entries' AND JSON_VALUE(new_row, '$.employee_id') = @employeeId
                ORDER BY id
                """,
                new { employeeId = ada.EmployeeId.ToString() }
            )
        );
        Assert.Equal(
            [("submitted", ada.AccountId, (long?)owner.AccountId), ("approved", boss.AccountId, null)],
            await api.QueryAsync<(string, long, long?)>(
                """
                SELECT JSON_VALUE(l.new_row, '$.status'), l.changed_by, l.acted_by
                FROM audit.change_log AS l JOIN app.months AS m ON m.id = l.row_id
                WHERE l.table_name = 'app.months' AND l.action = 'update' AND m.employee_id = @employeeId
                ORDER BY l.id
                """,
                new { ada.EmployeeId }
            )
        );
        Assert.Equal(
            [(ada.AccountId, (long?)owner.AccountId)],
            await api.QueryAsync<(long, long?)>(
                """
                SELECT user_id, acted_by FROM audit.call_log
                WHERE procedure_name = 'app.month_send' AND user_id = @accountId AND result = 'success'
                """,
                new { ada.AccountId }
            )
        );
    }
}
