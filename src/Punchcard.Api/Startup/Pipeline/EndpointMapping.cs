using Punchcard.Api.Common;
using Punchcard.Api.Common.Endpoints;

namespace Punchcard.Api.Startup.Pipeline;

internal static class EndpointMapping
{
    extension(WebApplication app)
    {
        public WebApplication MapPunchcardEndpoints()
        {
            app.MapOpenApi();
            app.MapHealthChecks(ApiEndpoints.Health);

            app.MapEndpointGroups();

            // Anything else under /api is a 404 as ProblemDetails, not an empty answer.
            app.Map(ApiEndpoints.Base + "/{**rest}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound));

            return app;
        }
    }
}
