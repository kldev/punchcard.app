using Punchcard.Api.Common;
using Punchcard.Api.Common.Endpoints;
using Punchcard.Api.Startup.Services;
using Scalar.AspNetCore;

namespace Punchcard.Api.Startup.Pipeline;

internal static class EndpointMapping
{
    extension(WebApplication app)
    {
        public WebApplication MapPunchcardEndpoints()
        {
            if (ApiDocs.Visible(app))
            {
                app.MapOpenApi(); // /openapi/v1.json
                app.MapScalarApiReference(ApiDocs.Route, o => o.WithTitle(ApiDocs.Title));
            }
            app.MapHealthChecks(ApiEndpoints.Health);

            app.MapEndpointGroups();

            // Anything else under /api is a 404 as ProblemDetails, not an empty answer.
            app.Map(ApiEndpoints.Base + "/{**rest}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound));

            return app;
        }
    }
}
