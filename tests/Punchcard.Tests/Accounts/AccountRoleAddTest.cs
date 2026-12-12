using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Punchcard.Api.Common;
using Punchcard.Api.Errors;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Security;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Accounts;

/// <summary>app.account_role_add through DbSession, as the system account.</summary>
[Collection(ApiCollection.Name)]
public sealed class AccountRoleAddTest(ApiFactory api)
{
    private Task<bool> AddAsync(long accountId, string role) =>
        api
            .Services.GetRequiredService<IServiceScopeFactory>()
            .RunAsync((db, _) => db.CallAsync(new AccountRoleAdd(accountId, role), Ct), Ct);

    [Fact]
    public async Task RoleIsAddedOnceAndARepeatChangesNothing()
    {
        var username = TestAccounts.NewUsername("role");
        var id = await api.CreateAccountAsync(username, Ct);

        Assert.True(await AddAsync(id, AccountRole.Manager));
        Assert.False(await AddAsync(id, AccountRole.Manager));

        Assert.Equal([AccountRole.Employee, AccountRole.Manager], await api.RolesAsync(username));
    }

    [Theory]
    [InlineData("admin", 51055, StatusCodes.Status400BadRequest)]
    [InlineData("", 51055, StatusCodes.Status400BadRequest)]
    public async Task UnknownRoleIsRefused(string role, int number, int status)
    {
        var id = await api.CreateAccountAsync(TestAccounts.NewUsername("role"), Ct);

        var refused = await Assert.ThrowsAsync<RefusedException>(() => AddAsync(id, role));

        Assert.Equal(
            (number, "#/role", status),
            (refused.Problems[0].Number, refused.Problems[0].Pointer, refused.Status)
        );
    }

    [Fact]
    public async Task OwnRolesAreNotChanged()
    {
        var refused = await Assert.ThrowsAsync<RefusedException>(async () =>
            await AddAsync(await api.SystemAccountIdAsync(), AccountRole.Owner)
        );

        Assert.Equal((51303, StatusCodes.Status403Forbidden), (refused.Problems[0].Number, refused.Status));
    }

    [Fact]
    public async Task MissingAccountIsNotFound()
    {
        var refused = await Assert.ThrowsAsync<RefusedException>(() => AddAsync(long.MaxValue, AccountRole.Owner));

        Assert.Equal((51404, StatusCodes.Status404NotFound), (refused.Problems[0].Number, refused.Status));
    }
}
