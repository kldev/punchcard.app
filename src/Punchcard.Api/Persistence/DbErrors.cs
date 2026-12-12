using System.Text.Json;
using Microsoft.Data.SqlClient;
using Punchcard.Api.Errors;

namespace Punchcard.Api.Persistence;

internal static class DbErrors
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>A THROW with a number from the catalogue becomes a refusal; anything else stays an error (500).</summary>
    public static RefusedException? Map(SqlException e) =>
        RefusedException.IsRefusal(e.Number) ? new RefusedException([new Problem(e.Number, null, e.Message)]) : null;

    /// <summary>The problems a procedure collected in @problems.</summary>
    public static RefusedException FromJson(string json) =>
        new(JsonSerializer.Deserialize<List<Problem>>(json, Json) ?? []);
}
