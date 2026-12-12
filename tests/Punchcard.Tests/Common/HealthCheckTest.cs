using Punchcard.Api.Common;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Common;

[Collection(ApiCollection.Name)]
public sealed class HealthCheckTest(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    
    [Fact]
    public async Task HealtCheckShoudReturnOk()
    {
        var client = api.CreateClient();

        var result = await client.GetAsync(ApiEndpoints.Health, Ct);
        result.EnsureSuccessStatusCode();
        
        
    }
}
