using System.Diagnostics.Metrics;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Security;
using Punchcard.Api.Telemetry;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Telemetry;

/// <summary>
/// The API's own metrics (PunchcardMetrics), recorded by real requests. Collected from the host's own meter factory, so
/// only this API's measurements count; the tests of the collection run one after another.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class PunchcardMetricsTest(ApiFactory api)
{
    private MetricCollector<T> Collect<T>(string instrument)
        where T : struct =>
        new(api.Services.GetRequiredService<IMeterFactory>(), PunchcardMetrics.MeterName, instrument);

    private static long Count(MetricCollector<long> collector, string tag, string value) =>
        collector.GetMeasurementSnapshot().Where(m => Equals(m.Tags[tag], value)).Sum(m => m.Value);

    private Task<HttpResponseMessage> SignInAsync(string username, string password) =>
        api.Client().PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(username, password), Ct);

    [Fact]
    public async Task Every_sign_in_attempt_is_counted_by_its_result()
    {
        var username = TestAccounts.NewUsername("metrics");
        await api.CreateAccountAsync(username, Ct);
        using var attempts = Collect<long>("punchcard.sign_in.attempts");

        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(username, TestAccounts.Password)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SignInAsync(username, "wrong-password")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await SignInAsync(TestAccounts.NewUsername("nobody"), "wrong-password")).StatusCode
        );

        Assert.Equal(1, Count(attempts, "result", SignInResult.SignedIn));
        Assert.Equal(1, Count(attempts, "result", SignInResult.WrongPassword));
        Assert.Equal(1, Count(attempts, "result", SignInResult.UnknownUser));
    }

    [Fact]
    public async Task A_lock_after_wrong_passwords_is_counted_once()
    {
        var username = TestAccounts.NewUsername("metrics-lock");
        await api.CreateAccountAsync(username, Ct);
        using var locks = Collect<long>("punchcard.sign_in.locks");

        for (var i = 0; i < 6; i++)
            await SignInAsync(username, "wrong-password");

        Assert.Equal(1, locks.GetMeasurementSnapshot().Sum(m => m.Value));
    }

    [Fact]
    public async Task A_created_account_and_its_procedure_call_are_measured()
    {
        var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        using var created = Collect<long>("punchcard.accounts.created");
        using var duration = Collect<double>("punchcard.procedure.duration");
        var username = TestAccounts.NewUsername("metrics-new");
        var request = new CreateAccount.Request(
            await api.CreateEmployeeAsync(username, Ct),
            username,
            "a-long-enough-password"
        );

        Assert.Equal(
            HttpStatusCode.Created,
            (await owner.PostAsJsonAsync(ApiEndpoints.Accounts.Create, request, Ct)).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await owner.PostAsJsonAsync(ApiEndpoints.Accounts.Create, request, Ct)).StatusCode
        );

        Assert.Equal(1, created.GetMeasurementSnapshot().Sum(m => m.Value));
        var calls = duration
            .GetMeasurementSnapshot()
            .Where(m => Equals(m.Tags["procedure"], "app.accounts_create"))
            .ToList();
        Assert.Equal(["success", "refused"], calls.Select(m => (string)m.Tags["result"]!));
        Assert.All(calls, m => Assert.True(m.Value >= 0));
    }
}
