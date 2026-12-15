using Dapper;
using Microsoft.Data.SqlClient;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Accounts;

/// <summary>
/// app.account_status_change keeps at least one active owner. As in <see cref="AccountRoleRemoveTest"/>, the other owners
/// are taken away inside a transaction this test rolls back.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class AccountStatusChangeTest(ApiFactory api)
{
    [Fact]
    public async Task TheLastActiveOwnerIsNotBlocked()
    {
        var systemId = await api.SystemAccountIdAsync();
        var lastOwner = await api.CreateAccountAsync(TestAccounts.NewUsername("lastowner"), Ct);
        await api.AddRoleAsync(lastOwner, "owner", Ct);

        await using var db = new SqlConnection(api.ConnectionString);
        await db.OpenAsync(Ct);
        await using var transaction = (SqlTransaction)await db.BeginTransactionAsync(Ct);
        await db.ExecuteAsync(
            "DELETE app.account_roles WHERE role = 'owner' AND account_id <> @lastOwner",
            new { lastOwner },
            transaction
        );

        var refused = await Assert.ThrowsAsync<SqlException>(() =>
            db.ExecuteAsync(
                "app.account_status_change",
                new
                {
                    user_id = systemId,
                    account_id = lastOwner,
                    status = "blocked",
                },
                transaction,
                commandType: System.Data.CommandType.StoredProcedure
            )
        );

        Assert.Equal(51905, refused.Number);
        await transaction.RollbackAsync(Ct);
    }

    [Fact]
    public async Task TodayIsTheDateInPoland()
    {
        var poland = TimeZoneInfo.FindSystemTimeZoneById("Europe/Warsaw");
        var expected = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, poland));

        var today = await api.QuerySingleAsync<DateTime>("SELECT today FROM app.company_today()");

        Assert.Equal(expected, DateOnly.FromDateTime(today));
    }
}
