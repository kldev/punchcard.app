using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Punchcard.Api.Persistence;
using Punchcard.Api.Persistence.Read;
using Punchcard.Api.Telemetry;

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
            builder.Services.AddSingleton<PunchcardMetrics>();

            // Reads: EF over views and table functions, no tracking, no SaveChanges.
            builder.Services.AddDbContext<ReadDbContext>(
                (sp, o) =>
                    o.UseAzureSql(sp.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString, sql =>
                            sql.UseCompatibilityLevel(170)
                        )
                        .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            );

            return builder;
        }
    }
}
