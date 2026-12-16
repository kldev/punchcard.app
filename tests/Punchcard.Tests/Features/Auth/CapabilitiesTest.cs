using Punchcard.Api.Common;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Features.Auth;
using Punchcard.Tests.Features.Months;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Auth;

/// <summary>What a person may do: the capabilities of their roles, in GET /api/auth/me and at the endpoints.</summary>
[Collection(ApiCollection.Name)]
public sealed class CapabilitiesTest(ApiFactory api)
{
    private static readonly string[] Managing =
    [
        Capability.RecordOwnHours,
        Capability.ReadAllHours,
        Capability.ReadPeople,
        Capability.ManageProjects,
        Capability.ManageAssignments,
        Capability.OpenProjectReports,
    ];

    [Fact]
    public void TheRolesGiveTheCapabilitiesOfTheDomainLibrary()
    {
        Assert.Equal([Capability.RecordOwnHours], Capability.Of([AccountRole.Employee]));
        Assert.Equal(Managing, Capability.Of([AccountRole.Employee, AccountRole.Manager]));
        Assert.Equal(Capability.All, Capability.Of([AccountRole.Employee, AccountRole.Owner]));
        Assert.Equal(Capability.All, Capability.Of([AccountRole.Manager, AccountRole.Owner]));
        Assert.Empty(Capability.Of([]));
    }

    [Fact]
    public void EveryCapabilityIsInTheDomainLibrary()
    {
        var library = File.ReadAllText(Path.Combine(ApiFactory.RepositoryRoot(), "docs", "domain-library.md"))
            .ReplaceLineEndings("\n");
        var table = library[library.IndexOf("### Capability", StringComparison.Ordinal)..];
        table = table[
            ..table.IndexOf("\n\n", table.IndexOf("| Code", StringComparison.Ordinal), StringComparison.Ordinal)
        ];

        Assert.Equal(
            Capability.All,
            table.Split('\n').Where(l => l.StartsWith("| `", StringComparison.Ordinal)).Select(l => l.Split('`')[1])
        );
    }

    [Fact]
    public async Task MeListsTheCapabilitiesAndWhetherSomebodyReportsToThePerson()
    {
        using var boss = await api.PersonAsync(AccountRole.Manager);
        using var ada = await api.PersonAsync();
        using var owner = await api.PersonAsync(AccountRole.Owner);
        await api.SuperviseAsync(ada, boss);

        var asBoss = await MeAsync(boss.Client);
        var asAda = await MeAsync(ada.Client);
        var asOwner = await MeAsync(owner.Client);

        Assert.Equal(Managing, asBoss.Capabilities);
        Assert.True(asBoss.HasPeople);
        Assert.Equal([Capability.RecordOwnHours], asAda.Capabilities);
        Assert.False(asAda.HasPeople);
        Assert.Equal(Capability.All, asOwner.Capabilities);
    }

    [Fact]
    public async Task ActingAsSomebodyTheOwnerHasTheirCapabilities()
    {
        using var owner = await api.PersonAsync(AccountRole.Owner);
        using var ada = await api.PersonAsync();

        (
            await owner.Client.PostAsJsonAsync(ApiEndpoints.Auth.ActAs, new ActAs.Request(ada.AccountId), Ct)
        ).EnsureSuccessStatusCode();

        Assert.Equal([Capability.RecordOwnHours], (await MeAsync(owner.Client)).Capabilities);
    }

    [Fact]
    public async Task WithATemporaryPasswordThereIsNoCapability()
    {
        using var owner = await api.PersonAsync(AccountRole.Owner);
        var username = TestAccounts.NewUsername("temp");
        var id = await api.CreateAccountAsync(username, Ct);
        await api.AddRoleAsync(id, AccountRole.Manager, Ct);
        (
            await owner.Client.PutAsJsonAsync(
                ApiEndpoints.Accounts.PasswordOf(id),
                new ResetPassword.Request("temporary-1"),
                Ct
            )
        ).EnsureSuccessStatusCode();
        using var client = api.Client();
        (
            await client.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, new SignIn.Request(username, "temporary-1"), Ct)
        ).EnsureSuccessStatusCode();

        var me = await MeAsync(client);

        Assert.True(me.MustChangePassword);
        Assert.Empty(me.Capabilities);
    }

    private static async Task<Me.Response> MeAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct))!;
}
