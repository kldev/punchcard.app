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

        Assert.Equal(51904, refused.Problems[0].Number);
        Assert.Equal(StatusCodes.Status409Conflict, refused.Status);
        Assert.Equal(
            1,
            await api.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM app.accounts WHERE username = @username",
                new { username }
            )
        );
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("a b")]
    [InlineData("ab ")]
    [InlineData("łucja")]
    [InlineData("a@b.pl")]
    [InlineData("abcdefghij.abcdefghij.abcdefghijk")] // 33
    public async Task UsernameBreakingItsRuleIsRefusedByTheProcedure(string username)
    {
        var refused = await Assert.ThrowsAsync<RefusedException>(() => api.CreateAccountAsync(username, Ct));

        Assert.Equal((51050, "#/username"), (refused.Problems[0].Number, refused.Problems[0].Pointer));
        Assert.Equal(StatusCodes.Status400BadRequest, refused.Status);
    }

    [Fact]
    public async Task ProcedureKeepsTheUsernameInLowerCaseSoAnotherCaseIsTaken()
    {
        var username = TestAccounts.NewUsername("case");
        var id = await api.CreateAccountAsync(username.ToUpperInvariant(), Ct);

        var refused = await Assert.ThrowsAsync<RefusedException>(() => api.CreateAccountAsync(username, Ct));

        Assert.Equal(51904, refused.Problems[0].Number);
        Assert.Equal(
            username,
            await api.QuerySingleAsync<string>("SELECT username FROM app.accounts WHERE id = @id", new { id })
        );
    }
}
