using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence.Read;

namespace Punchcard.Api.Telemetry;

public sealed class MonthsMetricsOptions
{
    /// <summary>How often the months are counted for the gauges (Metrics__MonthsInterval); default one minute.</summary>
    public TimeSpan MonthsInterval { get; init; } = TimeSpan.FromMinutes(1);
}

/// <summary>
/// Counts the months by status and finds the oldest one waiting for a decision, every
/// <see cref="MonthsMetricsOptions.MonthsInterval"/>, for the gauges of <see cref="PunchcardMetrics"/>: a gauge is read
/// by the exporter at any moment, so it reports the last count instead of asking the database then.
/// </summary>
public sealed class MonthsMetrics(
    IServiceScopeFactory scopes,
    PunchcardMetrics metrics,
    TimeProvider time,
    IOptions<MonthsMetricsOptions> options,
    ILogger<MonthsMetrics> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.MonthsInterval, time);
        do
        {
            try
            {
                metrics.MonthsRead(await ReadAsync(stoppingToken));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning(e, "Counting the months for the metrics failed");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>The months now.</summary>
    public async Task<MonthsSnapshot> ReadAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ReadDbContext>();
        var byStatus = await db
            .Months.GroupBy(m => m.Status)
            .Select(g => new { Status = g.Key, Count = g.LongCount() })
            .ToDictionaryAsync(g => g.Status, g => g.Count, ct);
        foreach (var status in MonthStatus.All)
            byStatus.TryAdd(status, 0);
        var oldest = await db
            .Months.Where(m => m.Status == MonthStatus.Submitted)
            .MinAsync(m => (DateTime?)m.StatusChangedAt, ct);
        return new MonthsSnapshot(
            byStatus,
            oldest is { } sent ? time.GetUtcNow().UtcDateTime - DateTime.SpecifyKind(sent, DateTimeKind.Utc) : null
        );
    }
}
