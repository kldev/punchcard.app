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

builder.Build().Run();
