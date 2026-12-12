using Punchcard.Api.Common;
using Punchcard.Api.Security;

namespace Punchcard.Api.Startup.Services;

public static class SecurityServices
{
    extension(WebApplicationBuilder builder)
    {
        public WebApplicationBuilder AddCurrentPerson()
        {
            builder.Services.AddScoped<CurrentPerson>();
            builder.Services.AddScoped<ICurrentPerson>(sp => sp.GetRequiredService<CurrentPerson>());
            return builder;
        }
    }
}