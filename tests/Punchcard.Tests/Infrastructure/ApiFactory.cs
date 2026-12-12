using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Networks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.MsSql;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Punchcard.Tests.Infrastructure;

public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string Database = "punchcard";
        
    private const string Password = "SqlServer@Password";

    public const string AdministratorPassword = "Administrator@Password";
    
    private readonly INetwork _network = new NetworkBuilder().Build();
    private readonly MsSqlContainer _sql;

    public ApiFactory()
    {
        _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/azure-sql-db-server:latest")
            // WithPassword, not MSSQL_SA_PASSWORD: the builder's readiness check (sqlcmd) logs in with this password.
            .WithPassword(Password)
            .WithNetwork(_network)
            .WithNetworkAliases("mssql")
            .WithEnvironment("MSSQL_MEMORY_LIMIT_MB", "4096")
            .WithEnvironment("TZ", "Europe/Warsaw")
            .Build();
    }

    /// <summary>Connection string to the application database (the container's default is master).</summary>
    public string ConnectionString =>
        new SqlConnectionStringBuilder(_sql.GetConnectionString())
        {
            InitialCatalog = Database,
        }.ConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        
        builder.UseSetting("Database:ConnectionString", ConnectionString);
        builder.UseSetting("OpenApi:Enabled", "true");
        builder.UseSetting("Seed:Passwords:administrator", AdministratorPassword);
        
    }
    public async ValueTask InitializeAsync()
    {
        await _network.CreateAsync();
        await _sql.StartAsync();
        await CreateDatabaseAsync();
        await MigrateAsync();
    }
    
    private async Task CreateDatabaseAsync()
    {
        await using var db = new SqlConnection(_sql.GetConnectionString());
        await db.OpenAsync();
        // No GO: it is a sqlcmd/SSMS batch separator, not T-SQL.
        var sql = $"""
            SET NOCOUNT ON;
            IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = N'{Database}')
            BEGIN
                CREATE DATABASE [{Database}];
            END;
            """;

        await db.ExecuteAsync(sql);
    }
    
    private async Task MigrateAsync()
    {
        var image = new ImageFromDockerfileBuilder()
            .WithDockerfileDirectory(Path.Combine(RepositoryRoot(), "db"))
            .WithName("punchcard-db:tests")
            .WithCleanUp(false)
            .Build();
        await image.CreateAsync();

        var liquibase = new ContainerBuilder(image)
            .WithNetwork(_network)
            .WithCommand(
                $"--url=jdbc:sqlserver://mssql;encrypt=true;databaseName={Database};trustServerCertificate=true;",
                $"--username=sa",
                $"--password={Password}",
                "--changelog-file=changelog.yaml",
                "update"
            )
            .Build();
        try
        {
            await liquibase.StartAsync();
            var exitCode = await liquibase.GetExitCodeAsync().WaitAsync(TimeSpan.FromMinutes(3));
            if (exitCode != 0)
            {
                var (stdout, stderr) = await liquibase.GetLogsAsync();
                throw new InvalidOperationException(
                    $"Liquibase update failed ({exitCode}):{Environment.NewLine}{stdout}{stderr}"
                );
            }
        }
        finally
        {
            await liquibase.DisposeAsync();
        }
    }
    
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _sql.DisposeAsync();
        await _network.DisposeAsync();
    }

    public static string RepositoryRoot()
    {
        for (
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            dir is not null;
            dir = dir.Parent
        )
            if (File.Exists(Path.Combine(dir.FullName, "Punchcard.slnx")))
                return dir.FullName;
        throw new InvalidOperationException("Punchcard.slnx not found above the test output.");
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}