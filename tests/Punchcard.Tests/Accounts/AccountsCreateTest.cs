using Microsoft.Data.SqlClient;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Accounts;

[Collection(ApiCollection.Name)]
public sealed class AccountsCreateTest(ApiFactory api)
{
    [Fact]
    public async Task TakenUsernameIsRefusedAsConflict()
    {
        var username = TestAccounts.NewUsername("taken");
        await api.CreateAccountAsync(username, Ct);

        var e = await Assert.ThrowsAsync<SqlException>(() => api.CreateAccountAsync(username, Ct));

        Assert.Equal(51901, e.Number);
        Assert.Equal(
            1,
            await api.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM app.accounts WHERE username = @username",
                new { username }
            )
        );
    }
}
