using Mediator;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Common.Behaviors;

/// <summary>
/// Every command runs in one transaction of DbSession: it begins before the handler and commits after the handler
/// returns. A handler that throws (a refusal, an error) commits nothing, and DbSession rolls back at the end of the
/// request. Queries pass straight through: they read with EF Core.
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
        var response = await next(message, cancellationToken);
        await db.CommitAsync(cancellationToken);
        return response;
    }
}
