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

// Liquibase from db/Dockerfile, as in docker compose: runs the changelog once and exits. Containers reach SQL Server
// by its resource name on the container port.
var migrate = builder
    .AddDockerfile("migrate", "../../db")
    .WithEnvironment(
        "LIQUIBASE_COMMAND_URL",
        $"jdbc:sqlserver://{sql.Resource.Name}:1433;databaseName={database.Resource.DatabaseName};encrypt=true;trustServerCertificate=true;"
    )
    .WithEnvironment("LIQUIBASE_COMMAND_USERNAME", "sa")
    .WithEnvironment("LIQUIBASE_COMMAND_PASSWORD", sql.Resource.PasswordParameter)
    .WithEnvironment("LIQUIBASE_COMMAND_CHANGELOG_FILE", "changelog.yaml")
    .WithArgs("update")
    .WaitFor(database);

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
    .WithEnvironment("Database__ConnectionString", database)
    .WithEnvironment("Seed__Passwords__administrator", adminPassword)
    .WithEnvironment("Seed__TestPassword", "user512!")
    .WithEnvironment("Seed__TestUsers", "10000")
    .WaitForCompletion(migrate);

// The API after the seed, so the accounts exist when it answers. https: the session cookie is Secure.
builder
    .AddDotnetProject("api", "../Punchcard.Api/Punchcard.Api.csproj", options => options.LaunchProfileName = "https")
    .WithEnvironment("Database__ConnectionString", database)
    .WithHttpHealthCheck("/health")
    .WithUrlForEndpoint("https", url =>
    {
        url.DisplayText = "Scalar";
        url.Url = "/docs";
    })
    .WaitForCompletion(seed);

builder.Build().Run();
