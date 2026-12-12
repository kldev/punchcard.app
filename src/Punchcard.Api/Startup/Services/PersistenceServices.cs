using Punchcard.Api.Persistence;

namespace Punchcard.Api.Startup.Services;

public static class PersistenceServices
{
    extension(WebApplicationBuilder builder)
    {
        public WebApplicationBuilder AddPersistence()
        {
            builder.Services.AddOptions<DatabaseOptions>().BindConfiguration("Database").ValidateOnStart();

            builder.Services.AddScoped<DbSession>();
            builder.Services.AddSingleton<CallLog>();

            return builder;
        }
    }
}
