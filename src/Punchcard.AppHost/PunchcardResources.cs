namespace Aspire.Hosting;

/// <summary>The resources of this AppHost that hide how they connect to the database.</summary>
public static class PunchcardResources
{
    /// <summary>
    /// Liquibase from the Dockerfile in <paramref name="contextPath"/>, as in docker compose: runs the changelog once against
    /// <paramref name="database"/> and exits; starts when the database exists. Containers reach SQL Server by its resource
    /// name on the container port.
    /// </summary>
    public static IResourceBuilder<ContainerResource> AddLiquibase(
        this IResourceBuilder<SqlServerDatabaseResource> database,
        string name,
        string contextPath
    )
    {
        var server = database.Resource.Parent;
        return database
            .ApplicationBuilder.AddDockerfile(name, contextPath)
            .WithEnvironment(
                "LIQUIBASE_COMMAND_URL",
                $"jdbc:sqlserver://{server.Name}:1433;databaseName={database.Resource.DatabaseName};encrypt=true;trustServerCertificate=true;"
            )
            .WithEnvironment("LIQUIBASE_COMMAND_USERNAME", "sa")
            .WithEnvironment("LIQUIBASE_COMMAND_PASSWORD", server.PasswordParameter)
            .WithEnvironment("LIQUIBASE_COMMAND_CHANGELOG_FILE", "changelog.yaml")
            .WithArgs("update")
            .WaitFor(database);
    }

    /// <summary>The database's connection string as the API reads it (Database__ConnectionString, DatabaseOptions).</summary>
    public static IResourceBuilder<T> WithDatabase<T>(
        this IResourceBuilder<T> resource,
        IResourceBuilder<SqlServerDatabaseResource> database
    )
        where T : IResourceWithEnvironment => resource.WithEnvironment("Database__ConnectionString", database);
}
