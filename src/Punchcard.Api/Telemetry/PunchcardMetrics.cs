using System.Diagnostics.Metrics;

namespace Punchcard.Api.Telemetry;

/// <summary>
/// The API's own metrics, next to the ASP.NET Core and runtime ones. ServiceDefaults listens to the meter named after the
/// application (<see cref="MeterName"/>), so Aspire's dashboard shows them under the api resource → Metrics. Labels never
/// carry names, projects or ids of people (docs/recording-hours.md, Metrics).
/// </summary>
public sealed class PunchcardMetrics
{
    public const string MeterName = "Punchcard.Api";

    private readonly Histogram<double> _procedureDuration;
    private readonly Counter<long> _signInAttempts;
    private readonly Counter<long> _signInLocks;
    private readonly Counter<long> _accountsCreated;
    private readonly Counter<long> _hoursSaves;
    private readonly Histogram<long> _hoursCells;
    private readonly Counter<long> _refusals;
    private MonthsSnapshot _months = MonthsSnapshot.None;

    public PunchcardMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);
        _procedureDuration = meter.CreateHistogram<double>(
            "punchcard.procedure.duration",
            unit: "ms",
            description: "Time of a write procedure call, by procedure and result (success, refused, error)."
        );
        _signInAttempts = meter.CreateCounter<long>(
            "punchcard.sign_in.attempts",
            unit: "{attempt}",
            description: "Sign-in attempts by result, as in audit.sign_in_log."
        );
        _signInLocks = meter.CreateCounter<long>(
            "punchcard.sign_in.locks",
            unit: "{lock}",
            description: "Accounts whose signing in was locked after wrong passwords."
        );
        _accountsCreated = meter.CreateCounter<long>(
            "punchcard.accounts.created",
            unit: "{account}",
            description: "Accounts created through the API."
        );
        _hoursSaves = meter.CreateCounter<long>(
            "punchcard.hours.saves",
            unit: "{save}",
            description: "Saves of a week of hours, by whether they changed anything (changed: true or false)."
        );
        _hoursCells = meter.CreateHistogram<long>(
            "punchcard.hours.cells",
            unit: "{cell}",
            description: "Cells of hours a save of a week added, changed and removed (change: added, changed, removed)."
        );
        _refusals = meter.CreateCounter<long>(
            "punchcard.refusals",
            unit: "{refusal}",
            description: "Refused requests by the number of their first problem (db/errors.md); 519xx are conflicts."
        );
        meter.CreateObservableGauge(
            "punchcard.months",
            () =>
                _months.ByStatus.Select(s => new Measurement<long>(
                    s.Value,
                    new KeyValuePair<string, object?>("status", s.Key)
                )),
            unit: "{month}",
            description: "Months of hours by status (draft, submitted, approved, returned); submitted wait for a decision."
        );
        meter.CreateObservableGauge(
            "punchcard.months.oldest_waiting",
            () =>
                _months.OldestWaiting is { } age
                    ? [new Measurement<double>(age.TotalSeconds)]
                    : Array.Empty<Measurement<double>>(),
            unit: "s",
            description: "Age of the oldest month waiting for a decision, since it was sent; none when none waits."
        );
    }

    public void ProcedureCalled(string procedure, string result, TimeSpan elapsed) =>
        _procedureDuration.Record(
            elapsed.TotalMilliseconds,
            new KeyValuePair<string, object?>("procedure", procedure),
            new KeyValuePair<string, object?>("result", result)
        );

    public void SignInAttempted(string result) =>
        _signInAttempts.Add(1, new KeyValuePair<string, object?>("result", result));

    public void SignInLocked() => _signInLocks.Add(1);

    public void AccountCreated() => _accountsCreated.Add(1);

    /// <summary>A save of a week: whether it changed anything, and how many cells it added, changed and removed.</summary>
    public void HoursSaved(int added, int changed, int removed)
    {
        _hoursSaves.Add(
            1,
            new KeyValuePair<string, object?>("changed", added + changed + removed > 0 ? "true" : "false")
        );
        _hoursCells.Record(added, new KeyValuePair<string, object?>("change", "added"));
        _hoursCells.Record(changed, new KeyValuePair<string, object?>("change", "changed"));
        _hoursCells.Record(removed, new KeyValuePair<string, object?>("change", "removed"));
    }

    /// <summary>A refused request, by its number.</summary>
    public void Refused(int number) => _refusals.Add(1, new KeyValuePair<string, object?>("number", number));

    /// <summary>The months as <see cref="MonthsMetrics"/> read them last; the gauges report these.</summary>
    public void MonthsRead(MonthsSnapshot months) => _months = months;
}

/// <summary>How many months there are by status, and how long the oldest one sent has waited.</summary>
public sealed record MonthsSnapshot(IReadOnlyDictionary<string, long> ByStatus, TimeSpan? OldestWaiting)
{
    public static readonly MonthsSnapshot None = new(new Dictionary<string, long>(), null);
}
