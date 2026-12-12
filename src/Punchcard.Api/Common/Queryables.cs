using System.Linq.Expressions;

namespace Punchcard.Api.Common;

public static class Queryables
{
    /// <summary>Orders by one key in the direction asked; chain ThenBy for a stable order.</summary>
    public static IOrderedQueryable<T> OrderBy<T, TKey>(
        this IQueryable<T> query,
        Expression<Func<T, TKey>> key,
        bool descending
    ) => descending ? query.OrderByDescending(key) : query.OrderBy(key);
}
