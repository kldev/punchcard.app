using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Features.Notifications;
using Punchcard.Api.Security;
using Punchcard.Tests.Features.Months;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Notifications;

/// <summary>/api/my/notifications over HTTP: the list, the unread count, marking read, deleting, whose they are.</summary>
[Collection(ApiCollection.Name)]
public sealed class MyNotificationsTest(ApiFactory api)
{
    private static async Task<SliceResponse<ListMyNotifications.Response>> ListAsync(HttpClient client) =>
        (
            await client.GetFromJsonAsync<SliceResponse<ListMyNotifications.Response>>(
                ApiEndpoints.Notifications.Mine,
                Ct
            )
        )!;

    private static async Task<int> UnreadAsync(HttpClient client) =>
        (
            await client.GetFromJsonAsync<CountUnreadNotifications.Response>(ApiEndpoints.Notifications.Unread, Ct)
        )!.Unread;

    /// <summary>A supervisor told of a month sent to them (a new test person is also told of their first assignment).</summary>
    private async Task<(Person Boss, Person Ada)> ToldAsync()
    {
        var boss = await api.PersonAsync();
        var ada = await api.SentAsync(boss);
        return (boss, ada);
    }

    [Fact]
    public async Task NewestFirstReadOneThenAll()
    {
        var (boss, ada) = await ToldAsync();
        using var _ = boss;
        using var __ = ada;

        var list = await ListAsync(boss.Client);
        Assert.Equal(["month", "assignment"], list.Content.Select(n => n.Kind));
        Assert.All(list.Content, n => Assert.Null(n.ReadAt));
        Assert.Equal(2, await UnreadAsync(boss.Client));

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await boss.Client.PutAsync(ApiEndpoints.Notifications.ReadOf(list.Content[0].Id), null, Ct)).StatusCode
        );
        Assert.Equal(1, await UnreadAsync(boss.Client));
        Assert.NotNull((await ListAsync(boss.Client)).Content[0].ReadAt);

        await boss.Client.PutAsync(ApiEndpoints.Notifications.ReadAll, null, Ct);
        Assert.Equal(0, await UnreadAsync(boss.Client));
    }

    [Fact]
    public async Task DeletedOneThenAllAndNeverSomebodyElses()
    {
        var (boss, ada) = await ToldAsync();
        using var _ = boss;
        using var __ = ada;
        var first = (await ListAsync(boss.Client)).Content[0];

        var other = await ada.Client.DeleteAsync(ApiEndpoints.Notifications.OneOf(first.Id), Ct);
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        Assert.Equal("51408", await ProjectTests.ProblemsAsync(other));
        var read = await ada.Client.PutAsync(ApiEndpoints.Notifications.ReadOf(first.Id), null, Ct);
        Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);

        Assert.Equal(
            HttpStatusCode.NoContent,
            (await boss.Client.DeleteAsync(ApiEndpoints.Notifications.OneOf(first.Id), Ct)).StatusCode
        );
        Assert.DoesNotContain((await ListAsync(boss.Client)).Content, n => n.Id == first.Id);

        await boss.Client.DeleteAsync(ApiEndpoints.Notifications.Mine, Ct);
        Assert.Empty((await ListAsync(boss.Client)).Content);
        Assert.NotEmpty((await ListAsync(ada.Client)).Content); // theirs stay
    }

    [Fact]
    public async Task ActingAsSomebodyTheOwnerReadsButChangesNothing()
    {
        var (boss, ada) = await ToldAsync();
        using var _ = boss;
        using var __ = ada;
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        (
            await owner.PostAsJsonAsync(ApiEndpoints.Auth.ActAs, new ActAs.Request(boss.AccountId), Ct)
        ).EnsureSuccessStatusCode();

        var theirs = await ListAsync(owner);
        var delete = await owner.DeleteAsync(ApiEndpoints.Notifications.Mine, Ct);
        var markRead = await owner.PutAsync(ApiEndpoints.Notifications.ReadAll, null, Ct);
        (await owner.DeleteAsync(ApiEndpoints.Auth.ActAs, Ct)).EnsureSuccessStatusCode();

        Assert.Equal((await ListAsync(boss.Client)).Content.Select(n => n.Id), theirs.Content.Select(n => n.Id));
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
        Assert.Equal("51310", await ProjectTests.ProblemsAsync(delete));
        Assert.Equal(HttpStatusCode.Forbidden, markRead.StatusCode);
        Assert.Equal(2, await UnreadAsync(boss.Client));
    }

    [Fact]
    public async Task WithoutASessionIs401()
    {
        using var client = api.Client();

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync(ApiEndpoints.Notifications.Unread, Ct)).StatusCode
        );
    }
}
