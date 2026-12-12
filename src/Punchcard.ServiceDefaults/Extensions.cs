using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Microsoft.Extensions.Hosting;

/// <summary>
/// Defaults every host of the project shares. OpenTelemetry: logs, metrics and traces are always recorded (ProblemDetails
/// keep their traceId), and exported only when OTEL_EXPORTER_OTLP_ENDPOINT is set - Aspire sets it for its dashboard;
/// docker compose, dotnet run and the tests export nothing and report no export errors.
/// </summary>
public static class ServiceDefaults
{
    /// <summary>Not traced: the health check runs every few seconds and would bury the requests.</summary>
    private const string HealthPath = "/health";

    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        var telemetry = builder
            .Services.AddOpenTelemetry()
            .WithMetrics(metrics =>
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    // The host's own meter, named after the application (Punchcard.Api: PunchcardMetrics).
                    .AddMeter(builder.Environment.ApplicationName)
            )
            .WithTracing(tracing =>
                tracing
                    .AddSource(builder.Environment.ApplicationName)
                    .AddAspNetCoreInstrumentation(aspNetCore =>
                        aspNetCore.Filter = context => !context.Request.Path.StartsWithSegments(HealthPath)
                    )
                    .AddHttpClientInstrumentation()
                    // Every procedure call and EF Core query is a span with its time.
                    .AddSqlClientInstrumentation()
            );

        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            telemetry.UseOtlpExporter();

        return builder;
    }
}
