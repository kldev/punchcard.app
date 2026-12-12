using System.Data;
using System.Diagnostics;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Punchcard.Api.Common;

namespace Punchcard.Api.Persistence;

public sealed class DatabaseOptions
{
    public required string ConnectionString { get; init; }
}

/// <summary>
/// One connection and one transaction for the writes of a request. Scoped. The transaction behavior opens it before the
/// handler and commits after; a handler only calls procedures.
/// </summary>
public sealed class DbSession(IOptions<DatabaseOptions> options, ICurrentPerson person, CallLog callLog)
    : IAsyncDisposable
{
    private SqlConnection? _connection;
    private SqlTransaction? _transaction;

    /// <summary>Opens the connection and starts the transaction.</summary>
    public async Task BeginAsync(CancellationToken ct)
    {
        if (_transaction is not null)
            return;

        _connection = new SqlConnection(options.Value.ConnectionString);
        await _connection.OpenAsync(ct);
        _transaction = (SqlTransaction)await _connection.BeginTransactionAsync(ct);
    }

    public async Task CommitAsync(CancellationToken ct)
    {
        if (_transaction is null)
            throw new InvalidOperationException("No transaction to commit.");

        await _transaction.CommitAsync(ct);
        await _transaction.DisposeAsync();
        _transaction = null;
    }

    /// <summary>
    /// Calls a write procedure. Adds @user_id from the session and @problems, turns a THROW from the catalogue and
    /// collected problems into one refusal, writes the call to the call log, and returns the parameters, so the caller
    /// reads its outputs.
    /// </summary>
    public async Task<DynamicParameters> ExecuteAsync(
        string procedure,
        DynamicParameters parameters,
        CancellationToken ct
    )
    {
        if (_connection is null || _transaction is null)
            throw new InvalidOperationException("Writes run inside a command. Was this called from a query?");

        // Who acts always comes from the session here, so no handler can pass somebody else.
        parameters.Id("user_id", person.UserId);
        parameters.Add("problems", dbType: DbType.String, direction: ParameterDirection.Output, size: -1);

        var described = CallLog.Describe(parameters);
        var started = Stopwatch.GetTimestamp();
        CallLogEntry Entry(string result, int? number = null, string? problems = null) =>
            new(
                person.UserId,
                procedure,
                described,
                result,
                number,
                problems,
                (int)Stopwatch.GetElapsedTime(started).TotalMilliseconds
            );

        try
        {
            await _connection.ExecuteAsync(
                new CommandDefinition(
                    procedure,
                    parameters,
                    _transaction,
                    commandType: CommandType.StoredProcedure,
                    cancellationToken: ct
                )
            );
        }
        catch (SqlException e)
        {
            var refused = DbErrors.Map(e);
            await callLog.WriteAsync(Entry(refused is null ? "error" : "refused", e.Number));
            if (refused is not null)
                throw refused;
            throw;
        }

        // Everything the procedure found wrong, reported together.
        if (parameters.Get<string?>("problems") is { } json)
        {
            var refused = DbErrors.FromJson(json);
            await callLog.WriteAsync(Entry("refused", refused.Problems[0].Number, json));
            throw refused;
        }

        await callLog.WriteAsync(Entry("success"));
        return parameters;
    }

    /// <summary>Rolls back whatever was not committed: a refusal or an error leaves no trace.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_transaction is not null)
            await _transaction.DisposeAsync();
        if (_connection is not null)
            await _connection.DisposeAsync();
    }
}
