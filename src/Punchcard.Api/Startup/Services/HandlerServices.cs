using Microsoft.Extensions.DependencyInjection.Extensions;
using Punchcard.Api.Common.Behaviors;

namespace Punchcard.Api.Startup.Services;

public static class HandlerServices
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>Mediator (source-generated): the handlers of this assembly and the pipeline around them.</summary>
        public WebApplicationBuilder AddHandlers()
        {
            // The clock of every rule about today (CompanyCalendar); tests may put another one in.
            builder.Services.TryAddSingleton(TimeProvider.System);

            builder.Services.AddMediator(options =>
            {
                // Scoped, never the default Singleton: handlers and behaviors take scoped services (DbSession).
                options.ServiceLifetime = ServiceLifetime.Scoped;
                options.Assemblies = [typeof(Program)];
                // Order = order of execution: the log wraps the transaction, so its time includes the commit.
                options.PipelineBehaviors = [typeof(LoggingBehavior<,>), typeof(TransactionBehavior<,>)];
            });
            return builder;
        }
    }
}
