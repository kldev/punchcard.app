using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Months;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Months;

/// <summary>
/// GET /api/months?status=approved&amp;status=returned: the decided months (Approvals, Decided) of the people one decides
/// about, and for an owner every approved month but their own; who decided; the filters.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ListDecidedMonthsTest(ApiFactory api)
{
    private const string Decided = "?status=approved&status=returned&pageSize=100";

    private static async Task<List<ListMonths.Response>> AllAsync(HttpClient client, string query = Decided)
    {
        var all = new List<ListMonths.Response>();
        for (var page = 1; ; page++)
        {
            var slice = (
                await client.GetFromJsonAsync<SliceResponse<ListMonths.Response>>(
                    $"{ApiEndpoints.Months.List}{query}&page={page}",
                    Ct
                )
            )!;
            all.AddRange(slice.Content);
            if (!slice.HasMore)
                return all;
        }
    }

    private static async Task ApproveAsync(Person boss, Person person)
    {
        var month = await person.MonthAsync();
        (
            await boss.Client.DecideAsync(
                ApiEndpoints.Months.ApproveOf(person.EmployeeId, MonthTests.LastMonth),
                month.RowVersion
            )
        ).EnsureSuccessStatusCode();
    }

    private static async Task ReturnAsync(Person boss, Person person)
    {
        var month = await person.MonthAsync();
        (
            await boss.Client.DecideAsync(
                ApiEndpoints.Months.ReturnOf(person.EmployeeId, MonthTests.LastMonth),
                month.RowVersion,
                "Please fix the Friday."
            )
        ).EnsureSuccessStatusCode();
    }

    private Task<string> NameOfAsync(Person person) =>
        api.QuerySingleAsync<string>("SELECT name FROM app.employees WHERE id = @id", new { id = person.EmployeeId });

    [Fact]
    public async Task ASupervisorSeesTheMonthsTheyDecidedWithWhoDecided()
    {
        using var boss = await api.PersonAsync();
        using var approved = await api.SentAsync(boss);
        using var returned = await api.SentAsync(boss);
        using var waiting = await api.SentAsync(boss);
        using var stranger = await api.SentAsync();
        await ApproveAsync(boss, approved);
        await ReturnAsync(boss, returned);

        var list = await AllAsync(boss.Client);

        Assert.Equal(
            [(approved.EmployeeId, MonthStatus.Approved), (returned.EmployeeId, MonthStatus.Returned)],
            list.Select(m => (m.EmployeeId, m.Status)).OrderBy(m => m.Status)
        );
        var name = await NameOfAsync(boss);
        Assert.All(list, m => Assert.Equal((MonthTests.LastMonth, name), (m.Month, m.StatusChangedByName)));
        // the waiting list stays as it was: only the sent month, without a query
        var waitingList = await boss.Client.GetFromJsonAsync<SliceResponse<ListMonths.Response>>(
            ApiEndpoints.Months.List,
            Ct
        );
        Assert.Equal([waiting.EmployeeId], waitingList!.Content.Select(m => m.EmployeeId));
    }

    [Fact]
    public async Task AnOwnerSeesEveryApprovedMonthButTheirOwn()
    {
        using var owner = await api.PersonAsync(AccountRole.Owner);
        using var other = await api.PersonAsync(AccountRole.Owner);
        using var boss = await api.PersonAsync();
        using var supervised = await api.SentAsync(boss);
        using var returned = await api.SentAsync(boss);
        await ApproveAsync(boss, supervised);
        await ReturnAsync(boss, returned);
        // the owner's own month, approved by another owner (nobody supervises them)
        await owner.SaveHoursAsync(8);
        await owner.SendMonthAsync();
        await ApproveAsync(other, owner);

        var ids = (await AllAsync(owner.Client, $"{Decided}&month={MonthTests.LastMonth:yyyy-MM-dd}"))
            .Select(m => m.EmployeeId)
            .ToList();

        Assert.Contains(supervised.EmployeeId, ids);
        Assert.DoesNotContain(returned.EmployeeId, ids); // returned by somebody else's supervisor: not theirs to decide
        Assert.DoesNotContain(owner.EmployeeId, ids);
        Assert.Contains(owner.EmployeeId, (await AllAsync(other.Client)).Select(m => m.EmployeeId));
    }

    [Fact]
    public async Task FiltersByStatusAndMonth()
    {
        using var boss = await api.PersonAsync();
        using var approved = await api.SentAsync(boss);
        using var returned = await api.SentAsync(boss);
        await ApproveAsync(boss, approved);
        await ReturnAsync(boss, returned);

        var onlyApproved = await AllAsync(boss.Client, "?status=approved&pageSize=100");
        var otherMonth = await AllAsync(
            boss.Client,
            $"{Decided}&month={MonthTests.LastMonth.AddMonths(-1):yyyy-MM-dd}"
        );
        var anyDay = await AllAsync(boss.Client, $"{Decided}&month={MonthTests.LastMonth.AddDays(20):yyyy-MM-dd}");

        Assert.Equal([approved.EmployeeId], onlyApproved.Select(m => m.EmployeeId));
        Assert.Empty(otherMonth);
        Assert.Equal(2, anyDay.Count);
    }

    [Theory]
    [InlineData("?status=draft")]
    [InlineData("?status=approved&status=closed")]
    public async Task AStatusOutsideTheListIs400(string query)
    {
        using var boss = await api.PersonAsync();

        var response = await boss.Client.GetAsync(ApiEndpoints.Months.List + query, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("Status", out _));
    }
}
