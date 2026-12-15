using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Auth;

/// <summary>PUT /api/auth/password over HTTP: the current password, the rules of the new one, the other sessions end.</summary>
[Collection(ApiCollection.Name)]
public sealed class ChangePasswordTest(ApiFactory api)
{
    private const string NewPassword = "changed-password-3";

    private async Task<(string Username, HttpClient Client)> SignedInAsync()
    {
        var username = TestAccounts.NewUsername("changer");
        await api.CreateAccountAsync(username, Ct);
        var client = api.Client();
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(client, username, TestAccounts.Password)).StatusCode);
        return (username, client);
    }

    private static Task<HttpResponseMessage> SignInAsync(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(username, password), Ct);

    private static Task<HttpResponseMessage> ChangeAsync(HttpClient client, string current, string next) =>
        client.PutAsJsonAsync(ApiEndpoints.Auth.Password, new ChangePassword.Request(current, next), Ct);

    private static async Task<string> ProblemsAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return string.Join(
            " ",
            problem
                .RootElement.GetProperty("problems")
                .EnumerateArray()
                .Select(p => $"{p.GetProperty("number").GetInt32()}{p.GetProperty("pointer").GetString()}")
        );
    }

    [Fact]
    public async Task NewPasswordSignsInAndOnlyTheOtherSessionsEnd()
    {
        var (username, client) = await SignedInAsync();
        using var _ = client;
        using var other = api.Client();
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(other, username, TestAccounts.Password)).StatusCode);

        var response = await ChangeAsync(client, TestAccounts.Password, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(ApiEndpoints.Auth.Me, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync(ApiEndpoints.Auth.Me, Ct)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await SignInAsync(api.Client(), username, TestAccounts.Password)).StatusCode
        );
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(api.Client(), username, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task WrongCurrentAndAWeakNewPasswordAre400TogetherAndChangeNothing()
    {
        var (username, client) = await SignedInAsync();
        using var _ = client;

        var response = await ChangeAsync(client, "not-my-password", "short");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("51053#/currentPassword 51051#/newPassword 51057#/newPassword", await ProblemsAsync(response));
        Assert.Equal(HttpStatusCode.OK, (await SignInAsync(api.Client(), username, TestAccounts.Password)).StatusCode);
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var response = await ChangeAsync(api.Client(), TestAccounts.Password, NewPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
