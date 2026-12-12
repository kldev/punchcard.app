using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Punchcard.Api.Persistence;

public sealed class DatabaseOptions
{
    public required string ConnectionString { get; init; }

    /// <summary>A new connection, closed; Dapper opens it for a single call.</summary>
    public SqlConnection Connect() => new(ConnectionString);
}

/// <summary>A stored procedure call: the one place that knows how a procedure is called with Dapper.</summary>
public static class StoredProcedures
{
    public static Task CallAsync(
        this SqlConnection connection,
        string procedure,
        DynamicParameters parameters,
        CancellationToken ct,
        SqlTransaction? transaction = null
    ) => connection.ExecuteAsync(Command(procedure, parameters, ct, transaction));

    /// <summary>A procedure that answers with one row or none, such as app.session_check.</summary>
    public static Task<T?> CallSingleOrDefaultAsync<T>(
        this SqlConnection connection,
        string procedure,
        DynamicParameters parameters,
        CancellationToken ct
    ) => connection.QuerySingleOrDefaultAsync<T>(Command(procedure, parameters, ct, null));

    private static CommandDefinition Command(
        string procedure,
        DynamicParameters parameters,
        CancellationToken ct,
        SqlTransaction? transaction
    ) => new(procedure, parameters, transaction, commandType: CommandType.StoredProcedure, cancellationToken: ct);
}
