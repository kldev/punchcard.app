using Punchcard.Api.Errors;

namespace Punchcard.Api.Startup.Services;

public static class ErrorHandlingServices
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>ProblemDetails for every error answer, refusals mapped by <see cref="GlobalExceptionHandler"/>.</summary>
        public WebApplicationBuilder AddErrorHandling()
        {
            builder.Services.AddProblemDetails();
            builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
            return builder;
        }
    }
}
