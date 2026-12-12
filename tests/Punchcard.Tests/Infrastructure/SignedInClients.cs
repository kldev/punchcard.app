using Microsoft.AspNetCore.Mvc.Testing;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;

namespace Punchcard.Tests.Infrastructure;

public static class SignedInClients
{
    /// <summary>
    /// A client over https (the session cookie is Secure), without a session. It keeps cookies as a browser does;
    /// without that, a test reads Set-Cookie and sends the key itself.
    /// </summary>
    public static HttpClient Client(this ApiFactory api, bool handleCookies = true) =>
        api.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = handleCookies,
            }
        );

    /// <summary>
    /// A new account of its own, an employee with the roles given too, signed in: the client sends its session cookie
    /// with every request.
    /// </summary>
    public static async Task<HttpClient> SignedInClientAsync(
        this ApiFactory api,
        CancellationToken ct,
        params string[] roles
    )
    {
        var username = TestAccounts.NewUsername("signed");
        var id = await api.CreateAccountAsync(username, ct);
        foreach (var role in roles)
            await api.AddRoleAsync(id, role, ct);

        var client = api.Client();
        var response = await client.PostAsJsonAsync(
            ApiEndpoints.Auth.SignIn,
            new SignIn.Request(username, TestAccounts.Password),
            ct
        );
        response.EnsureSuccessStatusCode();
        return client;
    }
}
