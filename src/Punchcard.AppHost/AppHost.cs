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

builder.Build().Run();
