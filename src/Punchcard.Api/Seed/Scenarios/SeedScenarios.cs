namespace Punchcard.Api.Seed.Scenarios;

/// <summary>
/// Demo data of a whole company, created after the seeded accounts when Seed__Scenario names it: people, accounts,
/// roles, projects, assignments, hours, months and their comments, each written through the procedures by the person
/// who would do it. Running it again changes nothing.
/// </summary>
public interface ISeedScenario
{
    string Name { get; }

    /// <returns>The process exit code: 0 when the scenario is there.</returns>
    Task<int> RunAsync(IServiceScopeFactory scopes, string password, CancellationToken ct);
}

/// <summary>The scenarios, by name.</summary>
public static class SeedScenarios
{
    public static IReadOnlyList<string> Names => [SoftwareHouse.ScenarioName];

    public static ISeedScenario? Find(string name, TimeProvider time, ILoggerFactory loggers) =>
        name.ToLowerInvariant() switch
        {
            SoftwareHouse.ScenarioName => new SoftwareHouse(time, loggers.CreateLogger<SoftwareHouse>()),
            _ => null,
        };
}
