
using Punchcard.Api.Health;

namespace Punchcard.Api.Startup.Services;

public static class HealthChecksServices
{
    extension(WebApplicationBuilder builder)
    {
        public WebApplicationBuilder AddHealthChecks()
        {
           builder
                .Services.AddHealthChecks()
                .AddCheck<SqlHealthCheck>("sql-server", tags: [HealthTags.Ready]);
            return builder;
        }
    }
}
