using System.Diagnostics.Metrics;

namespace Punchcard.Api.Telemetry;

/// <summary>
/// The API's own metrics, next to the ASP.NET Core and runtime ones. ServiceDefaults listens to the meter named after the
/// application (<see cref="MeterName"/>), so Aspire's dashboard shows them under the api resource → Metrics.
/// </summary>
public sealed class PunchcardMetrics
{
    public const string MeterName = "Punchcard.Api";

    private readonly Histogram<double> _procedureDuration;
    private readonly Counter<long> _signInAttempts;
    private readonly Counter<long> _signInLocks;
    private readonly Counter<long> _accountsCreated;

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
}
