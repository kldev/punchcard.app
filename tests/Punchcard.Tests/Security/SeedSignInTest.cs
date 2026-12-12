using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Security;

/// <summary>The accounts the seed creates sign in through the API with the passwords the seed was given.</summary>
[Collection(ApiCollection.Name)]
public sealed class SeedSignInTest(ApiFactory api) : IAsyncLifetime
{
    private const string TestPassword = "user512!";

    public async ValueTask InitializeAsync()
    {
        Assert.Equal(0, await api.Seeder(TestPassword, testUsers: 3).RunAsync(Ct));
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData("administrator", ApiFactory.AdministratorPassword)]
    [InlineData("anna.nowak", TestPassword)]
    [InlineData("jan.kowalski", TestPassword)]
    [InlineData("piotr.wisniewski", TestPassword)]
    [InlineData("user00001", TestPassword)]
    [InlineData("user00003", TestPassword)]
    public async Task SeededAccountSignsInAndIsThePersonOfTheNextRequest(string username, string password)
    {
        using var client = api.Client();

        var signIn = await client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(username, password), Ct);
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        var signedIn = await signIn.Content.ReadFromJsonAsync<SignIn.Response>(Ct);
        Assert.Equal(username, signedIn!.Username);

        var me = await client.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct);
        Assert.Equal(new Me.Response(signedIn.Id, username), me);
    }

    [Theory]
    [InlineData("administrator", TestPassword)] // the administrator has a password of its own
    [InlineData("anna.nowak", ApiFactory.AdministratorPassword)]
    [InlineData("user00001", "user512")]
    [InlineData("system", "")] // the system account has no password and never signs in
    [InlineData("user99999", TestPassword)] // not created: the seed made 3
    public async Task SeededAccountDoesNotSignInWithAnotherPassword(string username, string password)
    {
        using var client = api.Client();

        var signIn = await client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(username, password), Ct);

        Assert.NotEqual(HttpStatusCode.OK, signIn.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(ApiEndpoints.Auth.Me, Ct)).StatusCode);
    }
}
