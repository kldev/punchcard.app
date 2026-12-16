using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Features.Hours;
using Punchcard.Tests.Features.Months;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Security;

/// <summary>
/// app.session_check while an owner acts as another account: the request's person is that account with its roles; the
/// session lives and dies with the owner's account.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ActingSessionTest(ApiFactory api)
{
    private sealed record Owner(HttpClient Client, long AccountId, long SessionId) : IDisposable
    {
        public void Dispose() => Client.Dispose();
    }

    /// <summary>A signed-in owner whose session acts as the account, set straight in the table.</summary>
    private async Task<Owner> ActingOwnerAsync(long accountId)
    {
        var username = TestAccounts.NewUsername("owner");
        var ownerId = await api.CreateAccountAsync(username, Ct);
        await api.AddRoleAsync(ownerId, AccountRole.Owner, Ct);
        var client = api.Client();
        (
            await client.PostAsJsonAsync(
                ApiEndpoints.Auth.SignIn,
                new SignIn.Request(username, TestAccounts.Password),
                Ct
            )
        ).EnsureSuccessStatusCode();
        var sessionId = await api.QuerySingleAsync<long>(
            "SELECT MAX(id) FROM app.sessions WHERE account_id = @ownerId",
            new { ownerId }
        );
        await api.ExecuteSqlAsync(
            "UPDATE app.sessions SET acting_as_account_id = @accountId WHERE id = @sessionId",
            new { accountId, sessionId }
        );
        return new Owner(client, ownerId, sessionId);
    }

    private static async Task<Me.Response?> MeAsync(HttpClient client)
    {
        var response = await client.GetAsync(ApiEndpoints.Auth.Me, Ct);
        return response.StatusCode == HttpStatusCode.OK
            ? await response.Content.ReadFromJsonAsync<Me.Response>(Ct)
            : null;
    }

    [Fact]
    public async Task ThePersonIsTheOtherAccountWithItsRoles()
    {
        var other = await api.CreateAccountAsync(TestAccounts.NewUsername("other"), Ct);
        await api.AddRoleAsync(other, AccountRole.Manager, Ct);
        using var owner = await ActingOwnerAsync(other);

        var me = await MeAsync(owner.Client);

        Assert.Equal(other, me!.Id);
        Assert.Equal([AccountRole.Employee, AccountRole.Manager], me.Roles.Order());
    }

    [Fact]
    public async Task ABlockedOrTemporaryPasswordOfTheOtherAccountDoesNotStopTheOwner()
    {
        var other = await api.CreateAccountAsync(TestAccounts.NewUsername("other"), Ct);
        await api.ExecuteSqlAsync(
            "UPDATE app.accounts SET status = 'blocked', must_change_password = 1 WHERE id = @other",
            new { other }
        );
        using var owner = await ActingOwnerAsync(other);

        var me = await MeAsync(owner.Client);
        var week = await owner.Client.GetAsync(ApiEndpoints.Hours.WeekOf(new DateOnly(2026, 10, 5)), Ct);

        Assert.Equal((other, false), (me!.Id, me.MustChangePassword));
        Assert.Equal(HttpStatusCode.OK, week.StatusCode);
    }

    [Fact]
    public async Task BlockingTheOwnerEndsTheSession()
    {
        var other = await api.CreateAccountAsync(TestAccounts.NewUsername("other"), Ct);
        using var owner = await ActingOwnerAsync(other);

        await api.ExecuteSqlAsync(
            "UPDATE app.accounts SET status = 'blocked' WHERE id = @id",
            new { id = owner.AccountId }
        );

        Assert.Null(await MeAsync(owner.Client));
    }

    [Fact]
    public async Task AnOwnerWhoIsNoLongerAnOwnerIsThemselfAgain()
    {
        var other = await api.CreateAccountAsync(TestAccounts.NewUsername("other"), Ct);
        using var owner = await ActingOwnerAsync(other);

        await api.ExecuteSqlAsync(
            "DELETE app.account_roles WHERE account_id = @id AND role = 'owner'",
            new { id = owner.AccountId }
        );

        Assert.Equal(owner.AccountId, (await MeAsync(owner.Client))!.Id);
    }

    [Fact]
    public async Task WhatTheOwnerWritesAsTheAccountIsAuditedWithTheOwner()
    {
        using var person = await api.PersonAsync();
        await person.SaveHoursAsync(8); // the person themself
        using var owner = await ActingOwnerAsync(person.AccountId);

        var response = await owner.Client.PutAsJsonAsync(
            ApiEndpoints.Hours.WeekOf(MonthTests.Day.AddDays(1)),
            new SaveWeek.Request([new SaveWeek.CellInput(person.Code, MonthTests.Day.AddDays(1), 6)]),
            Ct
        );

        response.EnsureSuccessStatusCode();
        var changes = await api.QueryAsync<(long ChangedBy, long? ActedBy)>(
            """
            SELECT changed_by, acted_by FROM audit.change_log
            WHERE table_name = 'app.hours_entries' AND JSON_VALUE(new_row, '$.employee_id') = @employeeId
            ORDER BY id
            """,
            new { employeeId = person.EmployeeId.ToString() }
        );
        Assert.Equal([(person.AccountId, null), (person.AccountId, owner.AccountId)], changes);
        var calls = await api.QueryAsync<(long UserId, long? ActedBy)>(
            """
            SELECT user_id, acted_by FROM audit.call_log
            WHERE procedure_name = 'app.hours_week_save' AND user_id = @accountId
            ORDER BY id
            """,
            new { person.AccountId }
        );
        Assert.Equal([(person.AccountId, null), (person.AccountId, owner.AccountId)], calls);
    }
}
