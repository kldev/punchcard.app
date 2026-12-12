namespace Punchcard.Api.Persistence;

/// <summary>
/// The transaction of a write endpoint: begins before the handler and commits when the answer is a success. A refusal,
/// an error answer or an exception leave it uncommitted, and DbSession rolls it back at the end of the request.
/// </summary>
internal sealed class TransactionFilter(DbSession db) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var ct = context.HttpContext.RequestAborted;
        await db.BeginAsync(ct);

        var result = await next(context);
        if (IsSuccess(result))
            await db.CommitAsync(ct);
        return result;
    }

    private static bool IsSuccess(object? result) =>
        result switch
        {
            INestedHttpResult nested => IsSuccess(nested.Result),
            IStatusCodeHttpResult { StatusCode: { } status } => status < StatusCodes.Status400BadRequest,
            _ => true,
        };
}

public static class TransactionEndpoints
{
    /// <summary>Runs the endpoint in one transaction of DbSession.</summary>
    public static TBuilder WithTransaction<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder => builder.AddEndpointFilter<TBuilder, TransactionFilter>();
}
