using Mediator;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Common.Behaviors;

/// <summary>
/// Every command runs in one transaction of DbSession: it begins before the handler and commits after the handler
/// returns. A handler that throws (a refusal, an error) commits nothing: the behavior rolls back at once, so
/// the request may run another command (a bulk approval runs one per month). Queries pass straight through: they read with EF Core.
/// </summary>
public sealed class TransactionBehavior<TMessage, TResponse>(DbSession db) : IPipelineBehavior<TMessage, TResponse>
    where TMessage : notnull, IMessage
{
    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken
    )
    {
        if (message is not IBaseCommand)
            return await next(message, cancellationToken);

        await db.BeginAsync(cancellationToken);
        TResponse response;
        try
        {
            response = await next(message, cancellationToken);
        }
        catch
        {
            await db.RollbackAsync(CancellationToken.None);
            throw;
        }
        await db.CommitAsync(cancellationToken);
        return response;
    }
}
