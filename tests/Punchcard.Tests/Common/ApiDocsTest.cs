using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Punchcard.Api.Startup.Services;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Common;

/// <summary>Scalar and the OpenAPI document: hidden unless Development or ScalarVisible=true.</summary>
[Collection(ApiCollection.Name)]
public sealed class ApiDocsTest(ApiFactory api)
{
    private const string Document = "/openapi/v1.json";

    private HttpClient VisibleDocsClient() =>
        api.WithWebHostBuilder(b => b.UseSetting(ApiDocs.VisibleSetting, "true"))
            .CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    [Theory]
    [InlineData(ApiDocs.Route)]
    [InlineData(Document)]
    public async Task HiddenOutsideDevelopment(string path)
    {
        Assert.Equal(HttpStatusCode.NotFound, (await api.Client().GetAsync(path, Ct)).StatusCode);
    }

    [Fact]
    public async Task ScalarIsServedWhenVisible()
    {
        var response = await VisibleDocsClient().GetAsync(ApiDocs.Route, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task DocumentDescribesTheEndpointsWithOneSchemaPerSliceType()
    {
        using var document = JsonDocument.Parse(await VisibleDocsClient().GetStringAsync(Document, Ct));

        var paths = document.RootElement.GetProperty("paths");
        Assert.True(paths.GetProperty("/api/accounts").TryGetProperty("get", out _));
        Assert.True(paths.GetProperty("/api/accounts").TryGetProperty("post", out _));
        Assert.True(paths.TryGetProperty("/api/auth/sign-in", out _));

        var schemas = document
            .RootElement.GetProperty("components")
            .GetProperty("schemas")
            .EnumerateObject()
            .Select(s => s.Name)
            .ToList();
        Assert.Contains("CreateAccountRequest", schemas);
        Assert.Contains("CreateAccountResponse", schemas);
        Assert.Contains("SignInResponse", schemas);
        Assert.DoesNotContain("Response", schemas);
        // every list its own slice schema, not one SliceResponseOfResponse for all
        Assert.Contains("SliceResponseOfListAccountsResponse", schemas);
        Assert.Contains("SliceResponseOfListMyMonthsResponse", schemas);
        Assert.DoesNotContain("SliceResponseOfResponse", schemas);
    }
}
