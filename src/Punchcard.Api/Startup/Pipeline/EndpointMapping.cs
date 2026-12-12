using Punchcard.Api.Common;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Features.Auth;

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
            app.MapCreateAccount();
            app.MapSignIn();
            app.MapSignOut();
            app.MapMe();

            // Anything else under /api is a 404 as ProblemDetails, not an empty answer.
            app.Map(ApiEndpoints.Base + "/{**rest}", () => Results.Problem(statusCode: StatusCodes.Status404NotFound));

            return app;
        }
    }
}
