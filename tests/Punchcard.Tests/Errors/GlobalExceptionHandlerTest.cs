using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Punchcard.Api.Errors;
using Punchcard.Api.Startup.Services;

namespace Punchcard.Tests.Errors;

/// <summary>The error handling of the API on a small app of its own: endpoints that throw, no database.</summary>
public sealed class GlobalExceptionHandlerTest : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.AddErrorHandling();

        _app = builder.Build();
        _app.UseExceptionHandler();
        _app.MapGet(
            "/invalid",
            () =>
            {
                throw new RefusedException(
                    [
                        new Problem(51044, "#/username", "A username has 1 to 100 characters."),
                        new Problem(51045, "#/password", "A password has at least 12 characters."),
                    ]
                );
            }
        );
        _app.MapGet("/taken", () => { throw new RefusedException([new Problem(51901, null, "This username is already taken.")]); });
        _app.MapGet("/bug", () => { throw new InvalidOperationException("secret connection detail"); });

        await _app.StartAsync(Ct);
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    private async Task<(HttpStatusCode Status, string? ContentType, JsonElement Body)> GetAsync(string path)
    {
        var response = await _client.GetAsync(path, Ct);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
        return (response.StatusCode, response.Content.Headers.ContentType?.MediaType, body);
    }

    [Fact]
    public async Task RefusalIsBadRequestWithEveryProblem()
    {
        var (status, contentType, body) = await GetAsync("/invalid");

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("application/problem+json", contentType);
        Assert.Equal(400, body.GetProperty("status").GetInt32());
        Assert.Equal("A username has 1 to 100 characters.", body.GetProperty("detail").GetString());

        var problems = body.GetProperty("problems").EnumerateArray().ToList();
        Assert.Equal([51044, 51045], problems.Select(p => p.GetProperty("number").GetInt32()));
        Assert.Equal("#/username", problems[0].GetProperty("pointer").GetString());
        Assert.True(body.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task RefusalTakesTheStatusOfItsRange()
    {
        var (status, _, body) = await GetAsync("/taken");

        Assert.Equal(HttpStatusCode.Conflict, status);
        Assert.Equal(51901, body.GetProperty("problems")[0].GetProperty("number").GetInt32());
    }

    [Fact]
    public async Task OtherExceptionIsInternalServerErrorWithoutDetails()
    {
        var (status, contentType, body) = await GetAsync("/bug");

        Assert.Equal(HttpStatusCode.InternalServerError, status);
        Assert.Equal("application/problem+json", contentType);
        Assert.DoesNotContain("secret", body.GetRawText());
        Assert.False(body.TryGetProperty("problems", out _));
    }
}
