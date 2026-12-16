using System.Net;
using Punchcard.Api.Common;
using Punchcard.Api.Security;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Employees;

/// <summary>GET /api/employees/suggestions: at most 25 by name, found by name or username, former ones left out.</summary>
[Collection(ApiCollection.Name)]
public sealed class SuggestEmployeesTest(ApiFactory api)
{
    private static async Task<List<Suggestion>> SuggestAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<List<Suggestion>>($"{ApiEndpoints.Employees.Suggestions}?{query}", Ct))!;

    [Fact]
    public async Task ByNameOrUsernameWithTheUsernameUnder()
    {
        using var manager = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var prefix = $"g{Guid.NewGuid():N}"[..12];
        var ada = await api.CreateEmployeeAsync($"{prefix} Ada", Ct);
        var benName = $"Ben {Guid.NewGuid():N}"[..20]; // found by the username only
        var ben = await api.CreateEmployeeAsync(benName, Ct);
        await api.CreateAccountForAsync(ben, $"{prefix}.ben", Ct);

        var found = await SuggestAsync(manager, $"search={prefix}");

        Assert.Equal(
            [
                new Suggestion(ada.ToString(), $"{prefix} Ada", null),
                new Suggestion(ben.ToString(), benName, $"{prefix}.ben"),
            ],
            found.OrderBy(s => long.Parse(s.Id)) // Ada was made first
        );
    }

    [Fact]
    public async Task AtMost25AndOnlyThoseWhoWorkHereWhenAsked()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var prefix = $"h{Guid.NewGuid():N}"[..12];
        for (var i = 0; i < Suggestions.Top + 2; i++)
            await api.CreateEmployeeAsync($"{prefix} {i:00}", Ct);
        var former = await api.CreateEmployeeAsync($"{prefix} 00 former", Ct);
        await api.ExecuteSqlAsync(
            "UPDATE app.employees SET employed_to = DATEADD(DAY, -1, (SELECT today FROM app.company_today())) WHERE id = @former",
            new { former }
        );

        var all = await SuggestAsync(owner, $"search={prefix}");
        var employed = await SuggestAsync(owner, $"search={prefix}&employed=true");

        Assert.Equal(Suggestions.Top, all.Count);
        Assert.Contains(all, s => s.Id == former.ToString());
        Assert.DoesNotContain(employed, s => s.Id == former.ToString());
        Assert.Equal($"{prefix} 00", employed[0].Label);
        Assert.Equal(Suggestions.Top, (await SuggestAsync(owner)).Count); // no search: the first ones
    }

    [Fact]
    public async Task AnEmployeeIs403()
    {
        using var employee = await api.SignedInClientAsync(Ct);

        var response = await employee.GetAsync(ApiEndpoints.Employees.Suggestions, Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
