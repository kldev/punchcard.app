using System.Data;
using System.Diagnostics;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Punchcard.Api.Common;
using Punchcard.Api.Telemetry;

namespace Punchcard.Api.Persistence;

/// <summary>
/// One connection and one transaction for the writes of a request. Scoped. For every command, TransactionBehavior opens
/// it before the handler and commits after it returns; a handler only calls procedures.
/// </summary>
public sealed class DbSession(
    IOptions<DatabaseOptions> options,
    ICurrentPerson person,
    CallLog callLog,
    PunchcardMetrics metrics
) : IAsyncDisposable
{
    private bool _begun;
    private SqlConnection? _connection;
    private SqlTransaction? _transaction;

    /// <summary>
    /// Starts a unit of work. The connection and the transaction open with the first procedure call, so a command that
    /// writes nothing through DbSession (such as signing in) opens nothing.
    /// </summary>
    public Task BeginAsync(CancellationToken ct)
    {
        _begun = true;
        return Task.CompletedTask;
    }

    /// <summary>Commits what the unit of work wrote; nothing to do when it wrote nothing.</summary>
    public async Task CommitAsync(CancellationToken ct)
    {
        if (!_begun)
            throw new InvalidOperationException("No unit of work to commit.");

        _begun = false;
        if (_transaction is null)
            return;

        await _transaction.CommitAsync(ct);
        await _transaction.DisposeAsync();
        _transaction = null;
    }

    /// <summary>
    /// Ends a unit of work that threw: rolls back what it wrote, so the next unit of the same request (each month of a
    /// bulk approval) starts clean on the same connection. A THROW under XACT_ABORT has rolled back on the server already.
    /// </summary>
    public async Task RollbackAsync(CancellationToken ct)
    {
        _begun = false;
        if (_transaction is null)
            return;

        try
        {
            if (_transaction.Connection is not null)
                await _transaction.RollbackAsync(ct);
        }
        catch (Exception e) when (e is InvalidOperationException or SqlException)
        {
            // The server ended the transaction already.
        }
        await _transaction.DisposeAsync();
        _transaction = null;
    }

    private async Task<(SqlConnection, SqlTransaction)> TransactionAsync(CancellationToken ct)
    {
        if (!_begun)
            throw new InvalidOperationException("Writes run inside a command. Was this called from a query?");

        if (_connection is null)
        {
            _connection = options.Value.Connect();
            await _connection.OpenAsync(ct);
            await ActedByAsync(_connection, ct);
        }
        _transaction ??= (SqlTransaction)await _connection.BeginTransactionAsync(ct);
        return (_connection, _transaction);
    }

    /// <summary>
    /// While an owner acts as another account, the audit triggers (audit.change_record) read the owner from the
    /// connection's SESSION_CONTEXT acted_by. Read-only, so no procedure changes it; a pooled connection is reset before
    /// its next use.
    /// </summary>
    private async Task ActedByAsync(SqlConnection connection, CancellationToken ct)
    {
        if (person.ActedBy is not { } actedBy)
            return;

        await connection.ExecuteAsync(
            new CommandDefinition(
                "EXEC sys.sp_set_session_context @key = N'acted_by', @value = @actedBy, @read_only = 1",
                new { actedBy },
                cancellationToken: ct
            )
        );
    }

    /// <summary>Calls a write procedure described by its record and returns its result.</summary>
    public async Task<TResult> CallAsync<TResult>(IProcedure<TResult> procedure, CancellationToken ct) =>
        procedure.Result(await ExecuteAsync(procedure.Name, procedure.Parameters(), ct));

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
        var (connection, transaction) = await TransactionAsync(ct);

        // Who acts always comes from the session here, so no handler can pass somebody else.
        parameters.Id("user_id", person.UserId);
        parameters.Add("problems", dbType: DbType.String, direction: ParameterDirection.Output, size: -1);

        var described = CallLog.Describe(parameters);
        var started = Stopwatch.GetTimestamp();
        CallLogEntry Entry(string result, int? number = null, string? problems = null)
        {
            var elapsed = Stopwatch.GetElapsedTime(started);
            metrics.ProcedureCalled(procedure, result, elapsed);
            return new(
                person.UserId,
                procedure,
                described,
                result,
                number,
                problems,
                (int)elapsed.TotalMilliseconds,
                person.ActedBy
            );
        }

        try
        {
            await connection.CallAsync(procedure, parameters, ct, transaction);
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
