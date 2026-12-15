using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Features.Employees;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Employees;

/// <summary>
/// PUT /api/employees/{id}/name, /employment and /supervisor over HTTP: each change on its own, a repeat writes no audit
/// row, refusals with their numbers, the owner only, and the end of employment closing the account.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ChangeEmployeeTest(ApiFactory api)
{
    private static readonly DateOnly From = new(2026, 1, 1);

    private static string NewName() => $"Zmiana {Guid.NewGuid():N}"[..30];

    private Task<long> NewEmployeeAsync() => api.CreateEmployeeAsync(NewName(), Ct);

    private Task<int> UpdatesAsync(long id) =>
        api.QuerySingleAsync<int>(
            "SELECT COUNT(*) FROM audit.change_log WHERE table_name = 'app.employees' AND row_id = @id AND action = 'update'",
            new { id }
        );

    private Task<(string Name, long? SupervisorId, DateTime From, DateTime? To, long? ChangedBy)> RowAsync(long id) =>
        api.QuerySingleAsync<(string, long?, DateTime, DateTime?, long?)>(
            "SELECT name, supervisor_id, employed_from, employed_to, changed_by FROM app.employees WHERE id = @id",
            new { id }
        );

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

    private static Task<HttpResponseMessage> RenameAsync(HttpClient client, long id, string name) =>
        client.PutAsJsonAsync(ApiEndpoints.Employees.NameOf(id), new RenameEmployee.Request(name), Ct);

    private static Task<HttpResponseMessage> EmploymentAsync(HttpClient client, long id, DateOnly from, DateOnly? to) =>
        client.PutAsJsonAsync(ApiEndpoints.Employees.EmploymentOf(id), new ChangeEmployment.Request(from, to), Ct);

    private static Task<HttpResponseMessage> SupervisorAsync(HttpClient client, long id, long? supervisorId) =>
        client.PutAsJsonAsync(ApiEndpoints.Employees.SupervisorOf(id), new ChangeSupervisor.Request(supervisorId), Ct);

    private async Task<long> MyIdAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct))!.Id;

    [Fact]
    public async Task RenameChangesOnlyTheNameAndARepeatWritesNothing()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var id = await NewEmployeeAsync();
        var name = NewName();

        var first = await RenameAsync(owner, id, $" {name}  ");
        var again = await RenameAsync(owner, id, name);

        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NoContent), (first.StatusCode, again.StatusCode));
        Assert.Equal(
            (name, (long?)null, From.ToDateTime(TimeOnly.MinValue), (DateTime?)null, (long?)await MyIdAsync(owner)),
            await RowAsync(id)
        );
        Assert.Equal(1, await UpdatesAsync(id));
    }

    [Fact]
    public async Task RenameRefusesAnEmptyNameAndAMissingEmployee()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);

        var empty = await RenameAsync(owner, await NewEmployeeAsync(), "");
        var missing = await RenameAsync(owner, long.MaxValue, NewName());

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        using var problem = JsonDocument.Parse(await empty.Content.ReadAsStringAsync(Ct));
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("Name", out _));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal([(51404, null)], await ProblemsAsync(missing));
    }

    [Fact]
    public async Task EmploymentChangesOnlyTheDatesAndARepeatWritesNothing()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var id = await NewEmployeeAsync();
        var (from, to) = (new DateOnly(2026, 3, 1), new DateOnly(2027, 2, 28));

        var first = await EmploymentAsync(owner, id, from, to);
        var again = await EmploymentAsync(owner, id, from, to);
        var reopened = await EmploymentAsync(owner, id, from, null);

        Assert.All([first, again, reopened], r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        var row = await RowAsync(id);
        Assert.Equal((from.ToDateTime(TimeOnly.MinValue), (DateTime?)null), (row.From, row.To));
        Assert.Equal(2, await UpdatesAsync(id));
    }

    [Fact]
    public async Task EndOfEmploymentBeforeItsStartIs400WithItsField()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var id = await NewEmployeeAsync();

        var response = await EmploymentAsync(owner, id, From, From.AddDays(-1));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([(51054, "#/employedTo")], await ProblemsAsync(response));
        Assert.Equal(0, await UpdatesAsync(id));
    }

    [Fact]
    public async Task EndedEmploymentBlocksTheAccountFromTheNextDay()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var username = TestAccounts.NewUsername("leaver");
        var accountId = await api.CreateAccountAsync(username, Ct);
        var id = await api.QuerySingleAsync<long>(
            "SELECT employee_id FROM app.accounts WHERE id = @accountId",
            new { accountId }
        );
        using var leaver = api.Client();
        var signIn = new SignIn.Request(username, TestAccounts.Password);
        Assert.Equal(
            HttpStatusCode.OK,
            (await leaver.PostAsJsonAsync(ApiEndpoints.Auth.SignIn, signIn, Ct)).StatusCode
        );
        // Today in the company's time zone, as the database counts it.
        var today = DateOnly.FromDateTime(
            await api.QuerySingleAsync<DateTime>("SELECT today FROM app.company_today()")
        );

        // The last day is today: the person still works.
        await EmploymentAsync(owner, id, From, today);
        Assert.Equal(HttpStatusCode.OK, (await leaver.GetAsync(ApiEndpoints.Auth.Me, Ct)).StatusCode);

        // The last day was yesterday: the session ends, signing in is refused, the list shows the account blocked.
        await EmploymentAsync(owner, id, From, today.AddDays(-1));
        Assert.Equal(HttpStatusCode.Unauthorized, (await leaver.GetAsync(ApiEndpoints.Auth.Me, Ct)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await api.Client().PostAsJsonAsync(ApiEndpoints.Auth.SignIn, signIn, Ct)).StatusCode
        );
        Assert.Equal(
            AccountStatus.Blocked,
            await api.QuerySingleAsync<string>(
                "SELECT status FROM app.account_list WHERE id = @accountId",
                new { accountId }
            )
        );
        Assert.Equal(
            AccountStatus.Active,
            await api.QuerySingleAsync<string>(
                "SELECT status FROM app.accounts WHERE id = @accountId",
                new { accountId }
            )
        );
    }

    [Fact]
    public async Task SupervisorIsSetAndClearedAndARepeatWritesNothing()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var (id, supervisor) = (await NewEmployeeAsync(), await NewEmployeeAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await SupervisorAsync(owner, id, supervisor)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SupervisorAsync(owner, id, supervisor)).StatusCode);
        Assert.Equal((long?)supervisor, (await RowAsync(id)).SupervisorId);

        Assert.Equal(HttpStatusCode.NoContent, (await SupervisorAsync(owner, id, null)).StatusCode);
        Assert.Null((await RowAsync(id)).SupervisorId);
        Assert.Equal(2, await UpdatesAsync(id));
    }

    [Fact]
    public async Task SupervisorWhoIsTheEmployeeOrReportsToThemIs409()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var (ada, ben, cleo) = (await NewEmployeeAsync(), await NewEmployeeAsync(), await NewEmployeeAsync());
        await SupervisorAsync(owner, ben, ada); // Ben reports to Ada
        await SupervisorAsync(owner, cleo, ben); // Cleo reports to Ben

        var self = await SupervisorAsync(owner, ada, ada);
        var direct = await SupervisorAsync(owner, ada, ben);
        var indirect = await SupervisorAsync(owner, ada, cleo);

        Assert.All([self, direct, indirect], r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal([(51911, null)], await ProblemsAsync(indirect));
        Assert.Null((await RowAsync(ada)).SupervisorId);
    }

    [Fact]
    public async Task MissingEmployeeOrSupervisorIs404()
    {
        using var owner = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var id = await NewEmployeeAsync();

        var noEmployee = await SupervisorAsync(owner, long.MaxValue, id);
        var noSupervisor = await SupervisorAsync(owner, id, long.MaxValue);
        var noEmployment = await EmploymentAsync(owner, long.MaxValue, From, null);

        Assert.Equal([(51404, null)], await ProblemsAsync(noEmployee));
        Assert.Equal([(51406, null)], await ProblemsAsync(noSupervisor));
        Assert.Equal([(51404, null)], await ProblemsAsync(noEmployment));
        Assert.All([noEmployee, noSupervisor, noEmployment], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
    }

    [Theory]
    [InlineData(null)] // an employee only
    [InlineData(AccountRole.Manager)]
    public async Task WithoutTheOwnerRoleIs403AndChangesNothing(string? role)
    {
        using var client = await api.SignedInClientAsync(Ct, role is null ? [] : [role]);
        var id = await NewEmployeeAsync();

        var responses = new[]
        {
            await RenameAsync(client, id, NewName()),
            await EmploymentAsync(client, id, From, From),
            await SupervisorAsync(client, id, null),
        };

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
        Assert.Equal(0, await UpdatesAsync(id));
    }

    [Fact]
    public async Task WithoutSessionIs401()
    {
        var id = await NewEmployeeAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await RenameAsync(api.Client(), id, NewName())).StatusCode);
        Assert.Equal(0, await UpdatesAsync(id));
    }
}
