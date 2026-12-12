var builder = DistributedApplication.CreateBuilder(args);

// The same image as docker compose and the tests: Azure SQL Database's engine. The data volume keeps the database
// between runs; remove the volume in Docker to start from scratch.
var sql = builder
    .AddSqlServer("sql")
    .WithImage("mssql/azure-sql-db-server", "latest")
    .WithImageRegistry("mcr.microsoft.com")
    .WithDataVolume("punchcard-sql-data")
    .WithLifetime(ContainerLifetime.Persistent);

// Aspire creates the database when it is missing.
var database = sql.AddDatabase("punchcard");

// Liquibase from db/Dockerfile: runs the changelog once, then exits.
var migrate = database.AddLiquibase("migrate", "../../db");

// The administrator's password: generated on the first run and kept by Aspire (Parameters:admin-password in
// ~/.aspire/secrets/<UserSecretsId>/); the dashboard shows it under the parameter.
var adminPassword = builder.AddParameter(
    "admin-password",
    new GenerateParameterDefault { MinLength = 16, Special = false },
    secret: true,
    persist: true
);

// The API once with --seed, as the seed service of docker compose: creates the missing seeded accounts and roles and
// the test users (not a production project), then exits.
var seed = builder
    .AddDotnetProject("seed", "../Punchcard.Api/Punchcard.Api.csproj")
    .WithArgs("--seed")
    .WithDatabase(database)
    .WithEnvironment("Seed__Passwords__administrator", adminPassword)
    .WithEnvironment("Seed__TestPassword", "user512!")
    .WithEnvironment("Seed__TestUsers", "10000")
    .WaitForCompletion(migrate);

// The API after the seed, so the accounts exist when it answers. https: the session cookie is Secure.
builder
    .AddDotnetProject("api", "../Punchcard.Api/Punchcard.Api.csproj", options => options.LaunchProfileName = "https")
    .WithDatabase(database)
    .WithHttpHealthCheck("/health")
    .WithUrlForEndpoint("https", url =>
    {
        url.DisplayText = "Scalar";
        url.Url = "/docs";
    })
    .WaitForCompletion(seed);

builder.Build().Run();
