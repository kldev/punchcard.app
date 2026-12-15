using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Employees;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Employees;

/// <summary>GET /api/employees and GET /api/employees/{id} over HTTP: filters, order, slices, roles.</summary>
[Collection(ApiCollection.Name)]
public sealed class ReadEmployeesTest(ApiFactory api)
{
    private static readonly DateOnly From = new(2026, 1, 1);

    /// <summary>
    /// Under a prefix no other test uses: {prefix} Cleo (reports to Ben, has an account), {prefix} Ben, and
    /// {prefix} Ada, who left yesterday.
    /// </summary>
    private async Task<(string Prefix, long Ada, long Ben, long Cleo)> CreateEmployeesAsync()
    {
        var prefix = $"r{Guid.NewGuid():N}"[..12];
        var ben = await api.CreateEmployeeAsync($"{prefix} Ben", Ct);
        var ada = await api.CreateEmployeeAsync($"{prefix} Ada", Ct);
        var cleoAccount = await api.CreateAccountAsync($"{prefix}.cleo", Ct);
        var cleo = await api.QuerySingleAsync<long>(
            "SELECT employee_id FROM app.accounts WHERE id = @cleoAccount",
            new { cleoAccount }
        );
        await api.ExecuteSqlAsync(
            """
            UPDATE app.employees SET name = @prefix + N' Cleo', supervisor_id = @ben WHERE id = @cleo;
            UPDATE app.employees SET employed_to = DATEADD(DAY, -1, (SELECT today FROM app.company_today())) WHERE id = @ada;
            """,
            new
            {
                prefix,
                ben,
                cleo,
                ada,
            }
        );
        return (prefix, ada, ben, cleo);
    }

    private static async Task<SliceResponse<ListEmployees.Response>> GetAsync(HttpClient client, string query) =>
        (
            await client.GetFromJsonAsync<SliceResponse<ListEmployees.Response>>(
                $"{ApiEndpoints.Employees.List}?{query}",
                Ct
            )
        )!;

    private static string[] Names(SliceResponse<ListEmployees.Response> slice, string prefix) =>
        [.. slice.Content.Select(e => e.Name[(prefix.Length + 1)..])];

    private static async Task<int> ProblemNumberAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return problem.RootElement.GetProperty("problems")[0].GetProperty("number").GetInt32();
    }

    [Fact]
    public async Task ListIsByNameWithTheSupervisorTheAccountAndWhetherThePersonWorksHere()
    {
        var (prefix, ada, ben, cleo) = await CreateEmployeesAsync();
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);

        var all = await GetAsync(client, $"search={prefix}");

        Assert.Equal(["Ada", "Ben", "Cleo"], Names(all, prefix));
        Assert.False(all.HasMore);
        var cleoRow = all.Content[2];
        Assert.Equal(
            (cleo, (long?)ben, $"{prefix} Ben", $"{prefix}.cleo", true, From),
            (
                cleoRow.Id,
                cleoRow.SupervisorId,
                cleoRow.SupervisorName,
                cleoRow.Username,
                cleoRow.Employed,
                cleoRow.EmployedFrom
            )
        );
        Assert.Equal((ada, false), (all.Content[0].Id, all.Content[0].Employed));
        Assert.Null(all.Content[1].Username);
    }

    [Fact]
    public async Task FiltersAndSlices()
    {
        var (prefix, _, ben, _) = await CreateEmployeesAsync();
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);

        Assert.Equal(["Ben", "Cleo"], Names(await GetAsync(client, $"search={prefix}&employed=true"), prefix));
        Assert.Equal(["Ada"], Names(await GetAsync(client, $"search={prefix}&employed=false"), prefix));
        Assert.Equal(["Cleo"], Names(await GetAsync(client, $"search={prefix}&supervisorId={ben}"), prefix));
        Assert.Equal(["Cleo"], Names(await GetAsync(client, $"search={prefix}.CLEO"), prefix)); // the username

        var first = await GetAsync(client, $"search={prefix}&pageSize=2");
        var second = await GetAsync(client, $"search={prefix}&pageSize=2&page=2");
        Assert.Equal(["Ada", "Ben"], Names(first, prefix));
        Assert.True(first.HasMore);
        Assert.Equal(["Cleo"], Names(second, prefix));
        Assert.False(second.HasMore);
    }

    [Theory]
    [InlineData("page=0", "Page")]
    [InlineData("pageSize=101", "PageSize")]
    [InlineData("supervisorId=0", "SupervisorId")]
    public async Task InvalidQueryIsBadRequestNamingTheField(string query, string field)
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);

        var response = await client.GetAsync($"{ApiEndpoints.Employees.List}?{query}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task OneEmployee()
    {
        var (prefix, _, ben, cleo) = await CreateEmployeesAsync();
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Manager);

        var employee = (await client.GetFromJsonAsync<ListEmployees.Response>(ApiEndpoints.Employees.OneOf(cleo), Ct))!;

        Assert.Equal(($"{prefix} Cleo", (long?)ben), (employee.Name, employee.SupervisorId));
    }

    [Fact]
    public async Task EmployeeThatDoesNotExistIs404()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);

        var response = await client.GetAsync(ApiEndpoints.Employees.OneOf(long.MaxValue), Ct);

        Assert.Equal((HttpStatusCode.NotFound, 51404), (response.StatusCode, await ProblemNumberAsync(response)));
    }

    [Fact]
    public async Task AnEmployeeOnlyIs403AndWithoutSessionIs401()
    {
        using var employee = await api.SignedInClientAsync(Ct);

        var list = await employee.GetAsync(ApiEndpoints.Employees.List, Ct);
        var one = await employee.GetAsync(ApiEndpoints.Employees.OneOf(1), Ct);

        Assert.Equal((HttpStatusCode.Forbidden, 51300), (list.StatusCode, await ProblemNumberAsync(list)));
        Assert.Equal((HttpStatusCode.Forbidden, 51300), (one.StatusCode, await ProblemNumberAsync(one)));
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await api.Client().GetAsync(ApiEndpoints.Employees.List, Ct)).StatusCode
        );
    }
}
