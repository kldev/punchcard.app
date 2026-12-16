using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Hours;
using Punchcard.Api.Telemetry;
using Punchcard.Tests.Features.Months;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Telemetry;

/// <summary>The metrics of docs/recording-hours.md: saves and their cells, refusals by number, months by status.</summary>
[Collection(ApiCollection.Name)]
public sealed class MetricsTest(ApiFactory api) : IDisposable
{
    private readonly Measurements measurements = new();

    public void Dispose() => measurements.Dispose();

    [Fact]
    public async Task ASaveCountsItsCellsAndASaveWithoutChange()
    {
        using var ada = await api.PersonAsync();

        await ada.SaveHoursAsync(8);
        var first = measurements.Take();
        await SaveAgainAsync(ada);
        var second = measurements.Take();

        Assert.Equal([1L], first.Values("punchcard.hours.saves", "changed", "true"));
        Assert.Equal([1L], first.Values("punchcard.hours.cells", "change", "added"));
        Assert.Equal([0L], first.Values("punchcard.hours.cells", "change", "removed"));
        Assert.Equal([1L], second.Values("punchcard.hours.saves", "changed", "false"));
        Assert.Equal([0L], second.Values("punchcard.hours.cells", "change", "added"));
    }

    [Fact]
    public async Task ARefusalIsCountedByItsNumber()
    {
        using var ada = await api.PersonAsync();
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2);

        var response = await ada.Client.PutAsJsonAsync(
            ApiEndpoints.Hours.WeekOf(tomorrow),
            new SaveWeek.Request([new SaveWeek.CellInput(ada.Code, tomorrow, 8)]),
            Ct
        );

        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal([1L], measurements.Take().Values("punchcard.refusals", "number", 51004));
    }

    [Fact]
    public async Task MonthsAreCountedByStatusWithTheOldestWaiting()
    {
        using var ada = await api.SentAsync();
        var months = api.Services.GetServices<IHostedService>().OfType<MonthsMetrics>().Single();
        var metrics = api.Services.GetRequiredService<PunchcardMetrics>();

        metrics.MonthsRead(await months.ReadAsync(Ct));
        measurements.Observe();
        var taken = measurements.Take();

        Assert.True(taken.Values("punchcard.months", "status", MonthStatus.Submitted).Single() >= 1);
        Assert.Equal(MonthStatus.All.Length, taken.All("punchcard.months").Count);
        Assert.True(taken.All("punchcard.months.oldest_waiting").Single().Value > 0);
    }

    /// <summary>The same week as it is saved now: every cell with its version, nothing changes.</summary>
    private static async Task SaveAgainAsync(Person person)
    {
        var week = (
            await person.Client.GetFromJsonAsync<GetWeek.Response>(ApiEndpoints.Hours.WeekOf(MonthTests.Day), Ct)
        )!;
        var row = week.Rows.Single(r => r.Cells.Count > 0);
        var cell = row.Cells.Single();
        (
            await person.Client.PutAsJsonAsync(
                ApiEndpoints.Hours.WeekOf(MonthTests.Day),
                new SaveWeek.Request([
                    new SaveWeek.CellInput(row.ProjectCode, cell.Day, cell.Hours, cell.Note, cell.RowVersion),
                ]),
                Ct
            )
        ).EnsureSuccessStatusCode();
    }

    /// <summary>What the meter of the API records while a test runs.</summary>
    private sealed class Measurements : IDisposable
    {
        private readonly MeterListener listener = new();
        private readonly ConcurrentQueue<Measurement> queue = new();

        public Measurements()
        {
            listener.InstrumentPublished = (instrument, l) =>
            {
                if (instrument.Meter.Name == PunchcardMetrics.MeterName)
                    l.EnableMeasurementEvents(instrument);
            };
            listener.SetMeasurementEventCallback<long>((i, v, tags, _) => Add(i, v, tags));
            listener.SetMeasurementEventCallback<double>((i, v, tags, _) => Add(i, v, tags));
            listener.Start();
        }

        public void Observe() => listener.RecordObservableInstruments();

        /// <summary>Everything recorded since the last take.</summary>
        public Taken Take()
        {
            var taken = new List<Measurement>();
            while (queue.TryDequeue(out var m))
                taken.Add(m);
            return new Taken(taken);
        }

        public void Dispose() => listener.Dispose();

        private void Add(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags) =>
            queue.Enqueue(
                new Measurement(instrument.Name, value, tags.ToArray().ToDictionary(t => t.Key, t => t.Value))
            );
    }

    private sealed record Measurement(string Name, double Value, Dictionary<string, object?> Tags);

    private sealed record Taken(List<Measurement> Measurements)
    {
        public List<Measurement> All(string name) => [.. Measurements.Where(m => m.Name == name)];

        public List<long> Values(string name, string tag, object value) =>
            [.. All(name).Where(m => Equals(m.Tags.GetValueOrDefault(tag), value)).Select(m => (long)m.Value)];
    }
}
