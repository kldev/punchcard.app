using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Employees;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Employees;

/// <summary>POST /api/employees over HTTP, on SQL Server: the owner only, all problems at once, the supervisor.</summary>
[Collection(ApiCollection.Name)]
public sealed class CreateEmployeeTest(ApiFactory api)
{
    private static readonly DateOnly From = new(2026, 9, 28);

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, CreateEmployee.Request request) =>
        client.PostAsJsonAsync(ApiEndpoints.Employees.Create, request, Ct);

    private Task<int> CountAsync(string name) =>
        api.QuerySingleAsync<int>("SELECT COUNT(*) FROM app.employees WHERE name = @name", new { name });

    private static async Task<List<(int Number, string? Pointer)>> ProblemsAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return
        [
            .. problem
                .RootElement.GetProperty("problems")
                .EnumerateArray()
                .Select(p =>
                    (
                        p.GetProperty("number").GetInt32(),
                        p.TryGetProperty("pointer", out var pointer) ? pointer.GetString() : null
                    )
                ),
        ];
    }

    /// <summary>A name no other test uses, with Polish letters: the column keeps them.</summary>
    private static string NewName() => $"Łucja Żółć {Guid.NewGuid():N}"[..40];

    [Fact]
    public async Task OwnerAddsAnEmployeeWithoutAnAccount()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var supervisorId = await api.CreateEmployeeAsync(NewName(), Ct);
        var name = NewName();

        var response = await PostAsync(client, new CreateEmployee.Request($"  {name} ", From, null, supervisorId));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<CreateEmployee.Response>(Ct))!;
        Assert.Equal(name, created.Name);
        Assert.Equal(
            (name, (long?)supervisorId, From.ToDateTime(TimeOnly.MinValue), (DateTime?)null),
            await api.QuerySingleAsync<(string, long?, DateTime, DateTime?)>(
                "SELECT name, supervisor_id, employed_from, employed_to FROM app.employees WHERE id = @id",
                new { id = created.Id }
            )
        );
        Assert.Equal(
            0,
            await api.QuerySingleAsync<int>(
                "SELECT COUNT(*) FROM app.accounts WHERE employee_id = @id",
                new { id = created.Id }
            )
        );
        Assert.Equal(
            1,
            await api.QuerySingleAsync<int>(
                """
                SELECT COUNT(*) FROM audit.change_log
                WHERE table_name = 'app.employees' AND row_id = @id AND action = 'insert'
                """,
                new { id = created.Id }
            )
        );
    }

    [Fact]
    public async Task EndOfEmploymentBeforeItsStartIs400WithItsField()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var name = NewName();

        var response = await PostAsync(client, new CreateEmployee.Request(name, From, From.AddDays(-1)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([(51054, "#/employedTo")], await ProblemsAsync(response));
        Assert.Equal(0, await CountAsync(name));
    }

    [Fact]
    public async Task LastDayEqualToTheFirstIsAllowed()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);

        var response = await PostAsync(client, new CreateEmployee.Request(NewName(), From, From));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task SupervisorThatDoesNotExistIs404AndCreatesNothing()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var name = NewName();

        var response = await PostAsync(client, new CreateEmployee.Request(name, From, null, long.MaxValue));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(51406, (await ProblemsAsync(response))[0].Number);
        Assert.Equal(0, await CountAsync(name));
    }

    [Fact]
    public async Task TooLongNameIs400ByField()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);

        var response = await PostAsync(
            client,
            new CreateEmployee.Request(new string('n', EmployeeColumns.Name + 1), From)
        );

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("Name", out _));
    }

    [Theory]
    [InlineData(null)] // an employee only
    [InlineData(AccountRole.Manager)]
    public async Task WithoutTheOwnerRoleIs403AndCreatesNothing(string? role)
    {
        using var client = await api.SignedInClientAsync(Ct, role is null ? [] : [role]);
        var name = NewName();

        var response = await PostAsync(client, new CreateEmployee.Request(name, From));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(51300, (await ProblemsAsync(response))[0].Number);
        Assert.Equal(0, await CountAsync(name));
    }

    [Fact]
    public async Task WithoutSessionIs401AndCreatesNothing()
    {
        var name = NewName();

        var response = await PostAsync(api.Client(), new CreateEmployee.Request(name, From));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, await CountAsync(name));
    }
}
