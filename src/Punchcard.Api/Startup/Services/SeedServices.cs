using Punchcard.Api.Seed;

namespace Punchcard.Api.Startup.Services;

public static class SeedServices
{
    extension(WebApplicationBuilder builder)
    {
        public WebApplicationBuilder AddSeed()
        {
            builder.Services.AddOptions<SeedOptions>().BindConfiguration("Seed");
            builder.Services.AddSingleton<SeedAccounts>();
            return builder;
        }
    }
}
