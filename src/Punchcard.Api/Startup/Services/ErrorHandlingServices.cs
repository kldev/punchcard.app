using Microsoft.Extensions.DependencyInjection.Extensions;
using Punchcard.Api.Errors;
using Punchcard.Api.Telemetry;

namespace Punchcard.Api.Startup.Services;

public static class ErrorHandlingServices
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>ProblemDetails for every error answer, refusals mapped by <see cref="GlobalExceptionHandler"/>,
        /// invalid requests by the built-in validation.</summary>
        public WebApplicationBuilder AddErrorHandling()
        {
            builder.Services.AddProblemDetails();
            // Shape of the request (DataAnnotations, IValidatableObject) before the handler: 400 with errors by field.
            builder.Services.AddValidation();
            builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
            // Refusals are counted by number.
            builder.Services.TryAddSingleton<PunchcardMetrics>();
            return builder;
        }
    }
}
