using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Security;

/// <summary>The administrator the seed creates signs in through the API with the password the seed was given.</summary>
[Collection(ApiCollection.Name)]
public sealed class SeedSignInTest(ApiFactory api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        Assert.Equal(0, await api.Seeder().RunAsync(Ct));
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task TheAdministratorSignsInAndIsThePersonOfTheNextRequest()
    {
        using var client = api.Client();

        var signIn = await client.PostAsJsonAsync(
            ApiEndpoints.Auth.SignIn,
            new SignIn.Request("administrator", ApiFactory.AdministratorPassword),
            Ct
        );
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        var signedIn = await signIn.Content.ReadFromJsonAsync<SignIn.Response>(Ct);

        var me = (await client.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct))!;
        Assert.Equal((signedIn!.Id, "administrator"), (me.Id, me.Username));
        Assert.Equal(["employee", "owner"], me.Roles);
    }

    [Theory]
    [InlineData("administrator", Seeding.ScenarioPassword)] // the administrator has a password of its own
    [InlineData("system", "")] // the system account has no password and never signs in
    [InlineData("user00001", "user512!")] // test users are gone: demo data comes from a seed scenario
    public async Task SeededAccountDoesNotSignInWithAnotherPassword(string username, string password)
    {
        using var client = api.Client();

        var signIn = await client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(username, password), Ct);

        Assert.NotEqual(HttpStatusCode.OK, signIn.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(ApiEndpoints.Auth.Me, Ct)).StatusCode);
    }
}
