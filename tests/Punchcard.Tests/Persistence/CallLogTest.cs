using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Punchcard.Api.Persistence;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Persistence;

[Collection(ApiCollection.Name)]
public sealed class CallLogTest(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CallIsWrittenToTheCallLog()
    {
        var procedure = $"test_{Guid.NewGuid():N}";
        var callLog = api.Services.GetRequiredService<CallLog>();

        await callLog.WriteAsync(new CallLogEntry(7, procedure, """{"name":"x"}""", "refused", 51044, "[]", 12));

        await using var db = new SqlConnection(api.ConnectionString);
        var row = await db.QuerySingleAsync<(long? UserId, string Result, int? ErrorNumber, int DurationMs)>(
            "SELECT user_id, result, error_number, duration_ms FROM audit.call_log WHERE procedure_name = @procedure",
            new { procedure }
        );
        Assert.Equal((7L, "refused", 51044, 12), (row.UserId, row.Result, row.ErrorNumber, row.DurationMs));
    }
}
