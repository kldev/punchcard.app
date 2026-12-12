using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Accounts;

/// <summary>
/// app.tr_accounts_audit: signing in (last_sign_in_at, failed_attempts) writes no audit entry; inserts and any other
/// change do, and an update of many rows records only the rows with another change.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class AccountsAuditTest(ApiFactory api)
{
    private Task<int> EntriesAsync(long id, string action) =>
        api.QuerySingleAsync<int>(
            "SELECT COUNT(*) FROM audit.change_log WHERE table_name = 'app.accounts' AND row_id = @id AND action = @action",
            new { id, action }
        );

    [Fact]
    public async Task SigningInWritesNoAuditEntry()
    {
        var username = TestAccounts.NewUsername("quiet");
        var id = await api.CreateAccountAsync(username, Ct);

        var response = await api.Client()
            .PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(username, TestAccounts.Password), Ct);

        response.EnsureSuccessStatusCode();
        Assert.NotNull(
            await api.QuerySingleAsync<DateTime?>("SELECT last_sign_in_at FROM app.accounts WHERE id = @id", new { id })
        );
        Assert.Equal((1, 0), (await EntriesAsync(id, "insert"), await EntriesAsync(id, "update")));
    }

    [Fact]
    public async Task OnlyTheRowsWithAnotherChangeAreRecorded()
    {
        var quiet = await api.CreateAccountAsync(TestAccounts.NewUsername("quiet"), Ct);
        var loud = await api.CreateAccountAsync(TestAccounts.NewUsername("loud"), Ct);

        // One statement: quiet only signs in, loud signs in and is disabled.
        await api.ExecuteSqlAsync(
            """
            UPDATE app.accounts
            SET last_sign_in_at = SYSUTCDATETIME(), failed_attempts = 0,
                status = CASE WHEN id = @loud THEN 'disabled' ELSE status END
            WHERE id IN (@quiet, @loud)
            """,
            new { quiet, loud }
        );

        Assert.Equal(0, await EntriesAsync(quiet, "update"));
        Assert.Equal(1, await EntriesAsync(loud, "update"));
        Assert.Equal(
            "disabled",
            await api.QuerySingleAsync<string>(
                """
                SELECT JSON_VALUE(new_row, '$.status') FROM audit.change_log
                WHERE table_name = 'app.accounts' AND row_id = @loud AND action = 'update'
                """,
                new { loud }
            )
        );
    }

    [Fact]
    public async Task AFailedAttemptsChangeAloneIsQuietButALockIsRecorded()
    {
        var id = await api.CreateAccountAsync(TestAccounts.NewUsername("lock"), Ct);

        await api.ExecuteSqlAsync("UPDATE app.accounts SET failed_attempts = 3 WHERE id = @id", new { id });
        Assert.Equal(0, await EntriesAsync(id, "update"));

        await api.ExecuteSqlAsync(
            "UPDATE app.accounts SET failed_attempts = 5, locked_until = DATEADD(minute, 15, SYSUTCDATETIME()) WHERE id = @id",
            new { id }
        );
        Assert.Equal(1, await EntriesAsync(id, "update"));
    }
}
