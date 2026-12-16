var builder = DistributedApplication.CreateBuilder(args);

// Published to Azure: the API as an App Service web app (aspire publish writes the Bicep for the plan, the registry and
// the app), the database as Azure SQL Database with Entra ID sign-in (no SQL password).
builder.AddAzureAppServiceEnvironment("app-service");

// Run locally: Azure SQL Database as a container of Azure SQL Database's engine, the same image as docker compose and
// the tests. The data volume keeps the database between runs; ./start.sh aspire-reset removes it.
SqlServerServerResource? container = null;
var sql = builder
    .AddAzureSqlServer("sql")
    .RunAsContainer(local =>
    {
        container = local.Resource;
        local
            .WithImage("mssql/azure-sql-db-server", "latest")
            .WithImageRegistry("mcr.microsoft.com")
            .WithDataVolume("punchcard-sql-data")
            .WithLifetime(ContainerLifetime.Persistent);
    });

// Aspire creates the database when it is missing.
var database = sql.AddDatabase("punchcard");

var api = builder
    .AddDotnetProject("api", "../Punchcard.Api/Punchcard.Api.csproj", options => options.LaunchProfileName = "https")
    .WithDatabase(database)
    // App Service serves only external endpoints (it ends TLS itself and forwards http to the app).
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health");

// Migrations and the seed only when run locally: they run once and exit, which an App Service web app does not do.
// In Azure the changelog is applied separately (Liquibase with an Entra ID token), not by this AppHost.
if (builder.ExecutionContext.IsRunMode)
{
    // Liquibase from db/Dockerfile against the local container: runs the changelog once, then exits.
    var migrate = database.AddLiquibase("migrate", "../../db", container!);

    // The administrator's password: generated on the first run and kept by Aspire (Parameters:admin-password in
    // ~/.aspire/secrets/<UserSecretsId>/); the dashboard shows it under the parameter.
    var adminPassword = builder.AddParameter(
        "admin-password",
        new GenerateParameterDefault { MinLength = 16, Special = false },
        secret: true,
        persist: true
    );

    // The API once with --seed: creates the missing seeded accounts and roles and the demo data
    // of the scenario software-house, then exits.
    var seed = builder
        .AddDotnetProject("seed", "../Punchcard.Api/Punchcard.Api.csproj")
        .WithArgs("--seed")
        .WithDatabase(database)
        .WithEnvironment("Seed__Passwords__administrator", adminPassword)
        .WithEnvironment("Seed__Scenario", "software-house")
        .WithEnvironment("Seed__ScenarioPassword", "demo512!")
        .WaitForCompletion(migrate);

    // The API after the seed, so the accounts exist when it answers. https: the session cookie is Secure.
    api.WithUrlForEndpoint("https", url =>
        {
            url.DisplayText = "Scalar";
            url.Url = "/docs";
        })
        .WaitForCompletion(seed);
}

builder.Build().Run();
