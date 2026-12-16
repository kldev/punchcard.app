using System.Diagnostics;
using System.Text.Json;
using Dapper;
using Microsoft.Extensions.Options;

namespace Punchcard.Api.Persistence;

public sealed record CallLogEntry(
    long? UserId,
    string Procedure,
    string Parameters,
    string Result,
    int? ErrorNumber,
    string? Problems,
    int DurationMs,
    long? ActedBy = null
);

public sealed class CallLog(IOptions<DatabaseOptions> options, ILogger<CallLog> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly string[] Secret = ["password", "secret", "token"];
    private static readonly string[] Skipped = ["user_id", "problems"];

    public static string Describe(DynamicParameters parameters)
    {
        var lookup = (SqlMapper.IParameterLookup)parameters;
        var values = new Dictionary<string, object?>();

        foreach (var name in parameters.ParameterNames)
        {
            if (Skipped.Contains(name))
                continue;

            values[name] = Secret.Any(s => name.Contains(s, StringComparison.OrdinalIgnoreCase))
                ? "***"
                : lookup[name] switch
                {
                    byte[] bytes => "0x" + Convert.ToHexString(bytes),
                    DateTime { TimeOfDay.Ticks: 0 } day => DateOnly.FromDateTime(day),
                    var value => value,
                };
        }

        return JsonSerializer.Serialize(values, Json);
    }

    public async Task WriteAsync(CallLogEntry entry)
    {
        try
        {
            await using var connection = options.Value.Connect();
            await connection.CallAsync(
                "audit.call_log_add",
                new DynamicParameters()
                    .Id("user_id", entry.UserId)
                    .Id("acted_by", entry.ActedBy)
                    .Text("procedure_name", entry.Procedure, 260)
                    .Text("parameters", entry.Parameters, -1)
                    .Code("result", entry.Result, 10)
                    .Int("error_number", entry.ErrorNumber)
                    .Text("problems", entry.Problems, -1)
                    .Int("duration_ms", entry.DurationMs)
                    .Code("trace_id", Activity.Current?.Id, 55),
                CancellationToken.None // a cancelled request is still logged
            );
        }
        catch (Exception e)
        {
            logger.LogError(e, "Call of {Procedure} could not be written to the call log", entry.Procedure);
        }
    }
}
