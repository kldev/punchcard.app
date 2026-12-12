using Punchcard.Api.Common;
using Punchcard.Api.Features.Accounts;

namespace Punchcard.Api.Startup.Pipeline;

internal static class EndpointMapping
{
    extension(WebApplication app)
    {
        public WebApplication MapPunchcardEndpoints()
        {
            app.MapOpenApi();
            app.MapHealthChecks(ApiEndpoints.Health);

            app.MapListAccounts();
        
            app.Map("/api/{**rest}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound));
         
            return app;
        }
    }
}
