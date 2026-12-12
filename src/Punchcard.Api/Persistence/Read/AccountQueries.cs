namespace Punchcard.Api.Persistence.Read;

/// <summary>The conditions on app.account_list that more than one place asks for; each one is translated to SQL.</summary>
public static class AccountQueries
{
    public static IQueryable<AccountRow> WithId(this IQueryable<AccountRow> accounts, long? id) =>
        accounts.Where(a => a.Id == id);

    public static IQueryable<AccountRow> WithUsername(this IQueryable<AccountRow> accounts, string username) =>
        accounts.Where(a => a.Username == username);

    /// <summary>Part of the username, any case (the column's collation); none or blank = every account.</summary>
    public static IQueryable<AccountRow> Matching(this IQueryable<AccountRow> accounts, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return accounts;

        var term = search.Trim();
        return accounts.Where(a => a.Username.Contains(term));
    }

    /// <summary>Any of the statuses; none = every account.</summary>
    public static IQueryable<AccountRow> InStatus(
        this IQueryable<AccountRow> accounts,
        IReadOnlyCollection<string> statuses
    )
    {
        if (statuses.Count == 0)
            return accounts;

        var codes = statuses.ToArray();
        return accounts.Where(a => codes.Contains(a.Status));
    }
}
