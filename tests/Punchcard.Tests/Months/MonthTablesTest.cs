using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Punchcard.Api.Common;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Months;

/// <summary>The tables of the months: the codes of the API are those of the check constraints, comments keep their rules.</summary>
[Collection(ApiCollection.Name)]
public sealed partial class MonthTablesTest(ApiFactory api)
{
    [GeneratedRegex("'([a-z_]+)'")]
    private static partial Regex Quoted();

    private async Task<string[]> CodesAsync(string constraint)
    {
        var definition = await api.QuerySingleAsync<string>(
            "SELECT definition FROM sys.check_constraints WHERE name = @constraint",
            new { constraint }
        );
        return [.. Quoted().Matches(definition).Select(m => m.Groups[1].Value).Order()];
    }

    [Fact]
    public async Task TheCodesAreThoseOfTheDatabase()
    {
        Assert.Equal(MonthStatus.All.Order(), await CodesAsync("ck_months_status"));
        Assert.Equal(MonthAction.All.Order(), await CodesAsync("ck_month_comments_action"));
    }

    [Theory]
    [InlineData("'   '", null, "ck_month_comments_content")]
    [InlineData("N'Fine'", "'chat'", "ck_month_comments_action")]
    public async Task ACommentHasContentAndAKnownAction(string content, string? action, string constraint)
    {
        var accountId = await api.CreateAccountAsync(TestAccounts.NewUsername("comment"), Ct);
        var employeeId = await api.QuerySingleAsync<long>(
            "SELECT employee_id FROM app.accounts WHERE id = @accountId",
            new { accountId }
        );

        var error = await Assert.ThrowsAsync<SqlException>(() =>
            api.ExecuteSqlAsync(
                $"""
                SET XACT_ABORT ON;
                BEGIN TRANSACTION;
                INSERT app.months (employee_id, month, changed_by) VALUES (@employeeId, '2026-03-01', @accountId);
                INSERT app.month_comments (month_id, author_account_id, action, content)
                VALUES (SCOPE_IDENTITY(), @accountId, {action ?? "NULL"}, {content});
                COMMIT;
                """,
                new { employeeId, accountId }
            )
        );

        Assert.Contains(constraint, error.Message);
    }
}
