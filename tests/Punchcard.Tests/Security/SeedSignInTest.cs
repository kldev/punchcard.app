using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;
using Punchcard.Api.Seed;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Security;

/// <summary>The accounts the seed creates sign in through the API with the passwords the seed was given.</summary>
[Collection(ApiCollection.Name)]
public sealed class SeedSignInTest(ApiFactory api) : IAsyncLifetime
{
    private const string TestPassword = "user512!";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var seed = new SeedAccounts(
            api.Services.GetRequiredService<IOptions<DatabaseOptions>>(),
            Options.Create(
                new SeedOptions
                {
                    Passwords = new() { ["administrator"] = ApiFactory.AdministratorPassword },
                    TestPassword = TestPassword,
                    TestUsers = 3,
                }
            ),
            NullLogger<SeedAccounts>.Instance
        );
        Assert.Equal(0, await seed.RunAsync(Ct));
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // https: the session cookie is Secure. The client keeps the cookie between requests, as a browser does.
    private HttpClient Client() =>
        api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    [Theory]
    [InlineData("administrator", ApiFactory.AdministratorPassword)]
    [InlineData("anna.nowak", TestPassword)]
    [InlineData("jan.kowalski", TestPassword)]
    [InlineData("piotr.wisniewski", TestPassword)]
    [InlineData("user00001", TestPassword)]
    [InlineData("user00003", TestPassword)]
    public async Task SeededAccountSignsInAndIsThePersonOfTheNextRequest(string username, string password)
    {
        using var client = Client();

        var signIn = await client.PostAsJsonAsync(ApiEndpoints.SignIn, new SignIn.Request(username, password), Ct);
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        var signedIn = await signIn.Content.ReadFromJsonAsync<SignIn.Response>(Ct);
        Assert.Equal(username, signedIn!.Username);

        var me = await client.GetFromJsonAsync<Me.Response>(ApiEndpoints.Me, Ct);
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
        using var client = Client();

        var signIn = await client.PostAsJsonAsync(ApiEndpoints.SignIn, new SignIn.Request(username, password), Ct);

        Assert.NotEqual(HttpStatusCode.OK, signIn.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(ApiEndpoints.Me, Ct)).StatusCode);
    }
}
