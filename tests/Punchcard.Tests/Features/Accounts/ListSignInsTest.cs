using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Security;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Accounts;

/// <summary>GET /api/accounts/{id}/sign-ins over HTTP, on SQL Server: only an owner, newest first, filter and slices.</summary>
[Collection(ApiCollection.Name)]
public sealed class ListSignInsTest(ApiFactory api)
{
    private const string WrongPassword = "wrong-password";

    /// <summary>An account with two wrong passwords and then a sign-in: three attempts, the sign-in the newest.</summary>
    private async Task<long> AccountWithAttemptsAsync()
    {
        var username = TestAccounts.NewUsername("history");
        var id = await api.CreateAccountAsync(username, Ct);
        foreach (var password in new[] { WrongPassword, WrongPassword, TestAccounts.Password })
            await api.Client().PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(username, password), Ct);
        return id;
    }

    private static async Task<SliceResponse<ListSignIns.Response>> SliceAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SliceResponse<ListSignIns.Response>>(Ct))!;
    }

    [Fact]
    public async Task OwnerSeesTheAttemptsNewestFirst()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var id = await AccountWithAttemptsAsync();

        var slice = await SliceAsync(owner, ApiEndpoints.Accounts.SignInsOf(id));

        Assert.Equal(
            [SignInResult.SignedIn, SignInResult.WrongPassword, SignInResult.WrongPassword],
            slice.Content.Select(s => s.Result)
        );
        Assert.NotNull(slice.Content[0].SessionId);
        Assert.All(slice.Content.Skip(1), s => Assert.Null(s.SessionId));
        Assert.False(slice.HasMore);
    }

    [Fact]
    public async Task FilterAndSlices()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var id = await AccountWithAttemptsAsync();
        var url = ApiEndpoints.Accounts.SignInsOf(id);

        var wrong = await SliceAsync(owner, $"{url}?result={SignInResult.WrongPassword}");
        var first = await SliceAsync(owner, $"{url}?pageSize=2");
        var second = await SliceAsync(owner, $"{url}?pageSize=2&page=2");

        Assert.Equal(2, wrong.Content.Count);
        Assert.All(wrong.Content, s => Assert.Equal(SignInResult.WrongPassword, s.Result));
        Assert.Equal((2, true), (first.Content.Count, first.HasMore));
        Assert.Equal((1, false), (second.Content.Count, second.HasMore));
        Assert.Equal(SignInResult.WrongPassword, second.Content[0].Result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(AccountRole.Manager)]
    public async Task OnlyAnOwnerSeesTheHistory(string? role)
    {
        using var client = await api.SignedInClientAsync(Ct, role is null ? [] : [role]);
        var id = await AccountWithAttemptsAsync();

        var response = await client.GetAsync(ApiEndpoints.Accounts.SignInsOf(id), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal(51300, problem.RootElement.GetProperty("problems")[0].GetProperty("number").GetInt32());
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await api.Client().GetAsync(ApiEndpoints.Accounts.SignInsOf(1), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task MissingAccountIs404()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);

        var response = await owner.GetAsync(ApiEndpoints.Accounts.SignInsOf(long.MaxValue), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal(51404, problem.RootElement.GetProperty("problems")[0].GetProperty("number").GetInt32());
    }

    [Theory]
    [InlineData("result=unknown_user", "Result")]
    [InlineData("result=blocked", "Result")]
    [InlineData("pageSize=101", "PageSize")]
    [InlineData("page=0", "Page")]
    public async Task InvalidQueryIs400ByField(string query, string field)
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);

        var response = await owner.GetAsync($"{ApiEndpoints.Accounts.SignInsOf(1)}?{query}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty(field, out _));
    }
}
