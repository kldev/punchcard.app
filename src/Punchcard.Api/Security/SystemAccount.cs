using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Persistence;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Security;

/// <summary>
/// Work without a request, such as the seed: done as the account "system" through DbSession, so in one transaction, in
/// the call log and with the same refusals as a request.
/// </summary>
public static class SystemAccount
{
    public const string Username = "system";

    /// <summary>Runs the work in a scope of its own as the system account and commits what it wrote.</summary>
    public static async Task<T> RunAsync<T>(
        this IServiceScopeFactory scopes,
        Func<DbSession, ReadDbContext, Task<T>> work,
        CancellationToken ct
    )
    {
        await using var scope = scopes.CreateAsyncScope();
        var read = scope.ServiceProvider.GetRequiredService<ReadDbContext>();

        var systemId = await read
            .Accounts.Where(a => a.Username == Username)
            .Select(a => (long?)a.Id)
            .SingleOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("There is no system account. Did the migrations run?");
        scope.ServiceProvider.GetRequiredService<CurrentPerson>().SignedIn(systemId, []); // not a person: no role

        var db = scope.ServiceProvider.GetRequiredService<DbSession>();
        await db.BeginAsync(ct);
        var result = await work(db, read);
        await db.CommitAsync(ct);
        return result;
    }
}
