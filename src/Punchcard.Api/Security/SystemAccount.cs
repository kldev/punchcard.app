using Microsoft.EntityFrameworkCore;
using Punchcard.Api.Persistence;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Security;

/// <summary>
/// Work without a request, such as the seed: done as the account "system" (or, for a seed scenario, as one of its
/// people) through DbSession, so in one transaction, in the call log and with the same refusals as a request.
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
        long systemId;
        await using (var scope = scopes.CreateAsyncScope())
            systemId = await scope
                .ServiceProvider.GetRequiredService<ReadDbContext>()
                .Accounts.WithUsername(Username)
                .Select(a => (long?)a.Id)
                .SingleOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("There is no system account. Did the migrations run?");
        return await scopes.RunAsAsync(systemId, work, ct);
    }

    /// <summary>
    /// Runs the work in a scope of its own as the account and commits what it wrote. Roles are not given: procedures
    /// read them from the database, and only endpoints check <see cref="ICurrentPerson.Roles"/>.
    /// </summary>
    public static async Task<T> RunAsAsync<T>(
        this IServiceScopeFactory scopes,
        long accountId,
        Func<DbSession, ReadDbContext, Task<T>> work,
        CancellationToken ct
    )
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CurrentPerson>().SignedIn(accountId, []);

        var db = scope.ServiceProvider.GetRequiredService<DbSession>();
        await db.BeginAsync(ct);
        var result = await work(db, scope.ServiceProvider.GetRequiredService<ReadDbContext>());
        await db.CommitAsync(ct);
        return result;
    }
}
