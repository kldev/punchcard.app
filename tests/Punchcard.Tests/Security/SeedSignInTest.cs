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
    [InlineData("administrator", ApiFactory.AdministratorPassword, "employee,owner")]
    [InlineData("anna.nowak", TestPassword, "employee,manager")]
    [InlineData("jan.kowalski", TestPassword, "employee")]
    [InlineData("piotr.wisniewski", TestPassword, "employee")]
    [InlineData("user00001", TestPassword, "employee")]
    [InlineData("user00003", TestPassword, "employee")]
    public async Task SeededAccountSignsInAndIsThePersonOfTheNextRequest(string username, string password, string roles)
    {
        using var client = api.Client();

        var signIn = await client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(username, password), Ct);
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        var signedIn = await signIn.Content.ReadFromJsonAsync<SignIn.Response>(Ct);
        Assert.Equal(username, signedIn!.Username);

        var me = (await client.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct))!;
        Assert.Equal((signedIn.Id, username), (me.Id, me.Username));
        Assert.Equal(roles.Split(','), me.Roles);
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
