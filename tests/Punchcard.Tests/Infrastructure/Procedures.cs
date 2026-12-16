using System.Data;
using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Punchcard.Tests.Infrastructure;

/// <summary>Write procedures called straight, past the API and DbSession, as a given account.</summary>
public static class Procedures
{
    /// <summary>
    /// A write procedure as the account, past the API: "" when it went through, otherwise its problems as
    /// "51040 51044#/comment", or the number it threw.
    /// </summary>
    public static async Task<string> ProcedureAsync(this ApiFactory api, string procedure, long accountId, object args)
    {
        var parameters = new DynamicParameters(args);
        parameters.Add("user_id", accountId, DbType.Int64);
        parameters.Add("problems", dbType: DbType.String, direction: ParameterDirection.Output, size: -1);
        await using var db = new SqlConnection(api.ConnectionString);
        try
        {
            await db.ExecuteAsync(procedure, parameters, commandType: CommandType.StoredProcedure);
        }
        catch (SqlException e)
        {
            return e.Number.ToString();
        }
        return parameters.Get<string?>("problems") is { } json
            ? string.Join(
                " ",
                JsonDocument
                    .Parse(json)
                    .RootElement.EnumerateArray()
                    .Select(p =>
                        $"{p.GetProperty("number").GetInt32()}{(p.TryGetProperty("pointer", out var pointer) ? pointer.GetString() : "")}"
                    )
            )
            : "";
    }
}
