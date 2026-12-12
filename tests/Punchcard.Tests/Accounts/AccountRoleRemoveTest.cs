using Dapper;
using Microsoft.Data.SqlClient;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Accounts;

/// <summary>
/// app.account_role_remove keeps at least one active owner. The other tests share the database and its owners, so this
/// one takes them away inside a transaction it rolls back: nothing it changes is seen by another test.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class AccountRoleRemoveTest(ApiFactory api)
{
    [Fact]
    public async Task TheLastActiveOwnerKeepsTheRole()
    {
        var systemId = await api.SystemAccountIdAsync();
        var lastOwner = await api.CreateAccountAsync(TestAccounts.NewUsername("lastowner"), Ct);
        var disabledOwner = await api.CreateAccountAsync(TestAccounts.NewUsername("offowner"), Ct);
        await api.AddRoleAsync(lastOwner, "owner", Ct);
        await api.AddRoleAsync(disabledOwner, "owner", Ct);

        await using var db = new SqlConnection(api.ConnectionString);
        await db.OpenAsync(Ct);
        await using var transaction = (SqlTransaction)await db.BeginTransactionAsync(Ct);
        // Only lastOwner is an active owner: every other owner loses the role, disabledOwner keeps it but is disabled.
        await db.ExecuteAsync(
            """
            DELETE app.account_roles WHERE role = 'owner' AND account_id NOT IN (@lastOwner, @disabledOwner);
            UPDATE app.accounts SET status = 'disabled' WHERE id = @disabledOwner;
            """,
            new { lastOwner, disabledOwner },
            transaction
        );

        var refused = await Assert.ThrowsAsync<SqlException>(() =>
            db.ExecuteAsync(
                "app.account_role_remove",
                new
                {
                    user_id = systemId,
                    account_id = lastOwner,
                    role = "owner",
                },
                transaction,
                commandType: System.Data.CommandType.StoredProcedure
            )
        );

        Assert.Equal(51905, refused.Number);
        await transaction.RollbackAsync(Ct);
    }
}
