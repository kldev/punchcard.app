using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Punchcard.Api.Persistence;

namespace Punchcard.Api.Health;

/// <summary>The database answers: /health is unhealthy while SQL Server is not reachable.</summary>
internal sealed class SqlHealthCheck(IOptions<DatabaseOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default
    )
    {
        try
        {
            await using var db = options.Value.Connect();
            await db.OpenAsync(cancellationToken);
            await using var command = new SqlCommand("SELECT 1", db);
            await command.ExecuteScalarAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex) when (ex is SqlException or TimeoutException)
        {
            return HealthCheckResult.Unhealthy("SqlServer is not reachable.", ex);
        }
    }
}
