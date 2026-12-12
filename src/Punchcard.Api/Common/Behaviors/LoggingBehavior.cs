using System.Diagnostics;
using Mediator;

namespace Punchcard.Api.Common.Behaviors;

/// <summary>Every command and query: its name and how long it took, once for all handlers.</summary>
public sealed class LoggingBehavior<TMessage, TResponse>(ILogger<LoggingBehavior<TMessage, TResponse>> logger)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : notnull, IMessage
{
    // Slice messages are nested (CreateAccount.Command): the slice's name is the useful part.
    private static readonly string Name = typeof(TMessage).DeclaringType is { } slice
        ? $"{slice.Name}.{typeof(TMessage).Name}"
        : typeof(TMessage).Name;

    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken
    )
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            return await next(message, cancellationToken);
        }
        finally
        {
            logger.LogInformation(
                "{Message} handled in {ElapsedMs:0.0} ms",
                Name,
                Stopwatch.GetElapsedTime(started).TotalMilliseconds
            );
        }
    }
}
