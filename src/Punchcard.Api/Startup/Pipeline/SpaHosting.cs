using Punchcard.Api.Startup.Services;

namespace Punchcard.Api.Startup.Pipeline;

/// <summary>
/// The React page built by Vite into wwwroot (web/, `yarn build`): one host serves the API and the page, so the
/// session cookie needs no CORS. Without a build (tests, `dotnet run` before `yarn build`) there is nothing to serve.
/// </summary>
internal static class SpaHosting
{
    extension(WebApplication app)
    {
        /// <summary>Static files, before the session: a script or a font needs no person.</summary>
        public WebApplication UseSpaFiles()
        {
            app.UseDefaultFiles();
            app.UseStaticFiles();
            return app;
        }

        /// <summary>
        /// index.html for every other path, so a copied link or a refresh of /week opens that screen (the page routes
        /// itself). Mapped after the endpoints: /api, /health and the API docs keep their own answers, and an unknown
        /// /api path stays a ProblemDetails 404 (EndpointMapping). Where the docs are hidden, their paths stay a 404
        /// too, not the page.
        /// </summary>
        public WebApplication MapSpaFallback()
        {
            if (!ApiDocs.Visible(app))
            {
                app.Map(ApiDocs.Route + "/{**rest}", () => Results.NotFound());
                app.Map("/openapi/{**rest}", () => Results.NotFound());
            }
            app.MapFallbackToFile("index.html");
            return app;
        }
    }
}
