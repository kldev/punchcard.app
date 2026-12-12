using Aspire.Hosting.Azure;

namespace Aspire.Hosting;

/// <summary>The resources of this AppHost that hide how they connect to the database.</summary>
public static class PunchcardResources
{
    /// <summary>
    /// Liquibase from the Dockerfile in <paramref name="contextPath"/>, as in docker compose: runs the changelog once against
    /// <paramref name="database"/> and exits; starts when the database exists. Only for the local container of Azure SQL:
    /// <paramref name="container"/> is the SQL Server that RunAsContainer gives, reached by its resource name on the
    /// container port with the sa password.
    /// </summary>
    public static IResourceBuilder<ContainerResource> AddLiquibase(
        this IResourceBuilder<AzureSqlDatabaseResource> database,
        string name,
        string contextPath,
        SqlServerServerResource container
    ) =>
        database
            .ApplicationBuilder.AddDockerfile(name, contextPath)
            .WithEnvironment(
                "LIQUIBASE_COMMAND_URL",
                $"jdbc:sqlserver://{container.Name}:1433;databaseName={database.Resource.DatabaseName};encrypt=true;trustServerCertificate=true;"
            )
            .WithEnvironment("LIQUIBASE_COMMAND_USERNAME", "sa")
            .WithEnvironment("LIQUIBASE_COMMAND_PASSWORD", container.PasswordParameter)
            .WithEnvironment("LIQUIBASE_COMMAND_CHANGELOG_FILE", "changelog.yaml")
            .WithArgs("update")
            .WaitFor(database);

    /// <summary>
    /// The database's connection string as the API reads it (Database__ConnectionString, DatabaseOptions): sa and its
    /// password for the local container, Entra ID (Active Directory Default) in Azure.
    /// </summary>
    public static IResourceBuilder<T> WithDatabase<T>(
        this IResourceBuilder<T> resource,
        IResourceBuilder<AzureSqlDatabaseResource> database
    )
        where T : IResourceWithEnvironment => resource.WithEnvironment("Database__ConnectionString", database);
}
