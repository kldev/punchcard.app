using Microsoft.AspNetCore.Http;
using Punchcard.Api.Errors;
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

        var refused = await Assert.ThrowsAsync<RefusedException>(() => api.CreateAccountAsync(username, Ct));

        Assert.Equal(51901, refused.Problems[0].Number);
        Assert.Equal(StatusCodes.Status409Conflict, refused.Status);
        Assert.Equal(
            1,
            await api.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM app.accounts WHERE username = @username",
                new { username }
            )
        );
    }
}
