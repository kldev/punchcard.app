using System.Net;
using System.Text.Json;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Accounts;
using Punchcard.Api.Features.Auth;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Accounts;

/// <summary>POST /api/accounts over HTTP, on SQL Server: session, validation, the procedure's refusal and the transaction.</summary>
[Collection(ApiCollection.Name)]
public sealed class CreateAccountTest(ApiFactory api)
{
    private const string NewPassword = "new-account-1";

    /// <summary>POST /api/accounts for a new employee, or for the one given.</summary>
    private async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string username,
        string password,
        long? employeeId = null
    ) =>
        await client.PostAsJsonAsync(
            ApiEndpoints.Accounts.Create,
            new CreateAccount.Request(
                employeeId ?? await api.CreateEmployeeAsync(TestAccounts.NewUsername("employee"), Ct),
                username,
                password
            ),
            Ct
        );

    private static async Task<int> ProblemNumberAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return problem.RootElement.GetProperty("problems")[0].GetProperty("number").GetInt32();
    }

    [Fact]
    public async Task TheAccountBelongsToTheEmployee()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var username = TestAccounts.NewUsername("ofemployee");
        var employeeId = await api.CreateEmployeeAsync("Łucja Żółć", Ct);

        var response = await PostAsync(client, username, NewPassword, employeeId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<CreateAccount.Response>(Ct))!;
        Assert.Equal(employeeId, created.EmployeeId);
        Assert.Equal(
            (employeeId, "Łucja Żółć"),
            await api.QuerySingleAsync<(long, string)>(
                """
                SELECT e.id, e.name FROM app.accounts AS a JOIN app.employees AS e ON e.id = a.employee_id
                WHERE a.id = @id
                """,
                new { id = created.Id }
            )
        );
    }

    [Fact]
    public async Task EmployeeThatDoesNotExistIs404AndCreatesNothing()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var username = TestAccounts.NewUsername("noemployee");

        var response = await PostAsync(client, username, NewPassword, employeeId: long.MaxValue);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(51404, await ProblemNumberAsync(response));
        Assert.Equal(0, await CountAsync(username));
    }

    [Fact]
    public async Task SecondAccountOfAnEmployeeIs409AndCreatesNothing()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var first = TestAccounts.NewUsername("first");
        var second = TestAccounts.NewUsername("second");
        var employeeId = await api.CreateEmployeeAsync(first, Ct);
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(client, first, NewPassword, employeeId)).StatusCode);

        var response = await PostAsync(client, second, NewPassword, employeeId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(51910, await ProblemNumberAsync(response));
        Assert.Equal(0, await CountAsync(second));
    }

    private Task<int> CountAsync(string username) =>
        api.QuerySingleAsync<int>("SELECT COUNT(*) FROM app.accounts WHERE username = @username", new { username });

    [Fact]
    public async Task OwnerCreatesAnAccountThatSignsInWithATemporaryPassword()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var me = (await client.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct))!;
        var username = TestAccounts.NewUsername("created");

        var response = await PostAsync(client, username, NewPassword);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<CreateAccount.Response>(Ct))!;
        Assert.Equal(username, created.Username);
        Assert.Equal(
            (AccountStatus.Active, me.Id, true),
            await api.QuerySingleAsync<(string, long, bool)>(
                "SELECT status, changed_by, must_change_password FROM app.accounts WHERE id = @id",
                new { id = created.Id }
            )
        );

        Assert.Equal(["employee"], await api.RolesAsync(username));

        using var newcomer = api.Client();
        var signIn = await newcomer.PostAsJsonAsync(
            ApiEndpoints.Auth.SignIn,
            new SignIn.Request(username, NewPassword),
            Ct
        );
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        Assert.True((await newcomer.GetFromJsonAsync<Me.Response>(ApiEndpoints.Auth.Me, Ct))!.MustChangePassword);
    }

    [Theory]
    [InlineData(null)] // an employee only
    [InlineData(AccountRole.Manager)]
    public async Task WithoutTheOwnerRoleIs403AndCreatesNothing(string? role)
    {
        using var client = await api.SignedInClientAsync(Ct, role is null ? [] : [role]);
        var username = TestAccounts.NewUsername("notowner");

        var response = await PostAsync(client, username, NewPassword);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal(51300, problem.RootElement.GetProperty("problems")[0].GetProperty("number").GetInt32());
        Assert.Equal(0, await CountAsync(username));
    }

    [Fact]
    public async Task WithoutSessionIs401AndCreatesNothing()
    {
        var username = TestAccounts.NewUsername("nosession");

        var response = await PostAsync(api.Client(), username, NewPassword);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, await CountAsync(username));
    }

    [Fact]
    public async Task TakenUsernameIs409WithTheProceduresProblem()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var username = TestAccounts.NewUsername("taken");
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(client, username, NewPassword)).StatusCode);

        var response = await PostAsync(client, username, NewPassword);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal(51904, problem.RootElement.GetProperty("problems")[0].GetProperty("number").GetInt32());
        Assert.Equal(1, await CountAsync(username));
    }

    [Theory]
    [InlineData("", NewPassword, "Username")]
    [InlineData("x", "", "Password")]
    public async Task InvalidRequestIs400ByField(string username, string password, string field)
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);

        var response = await PostAsync(client, username, password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Theory]
    [InlineData("sh0rt", new[] { 51051 })]
    [InlineData("only-letters", new[] { 51057 })]
    [InlineData("123456789", new[] { 51057 })]
    [InlineData("{username}", new[] { 51052 })]
    [InlineData("{USERNAME}", new[] { 51052 })]
    public async Task PasswordBreakingItsRulesIs400WithTheirNumbers(string password, int[] numbers)
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var username = TestAccounts.NewUsername("rules");
        password = password.Replace("{username}", username).Replace("{USERNAME}", username.ToUpperInvariant());

        var response = await PostAsync(client, username, password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var problems = problem.RootElement.GetProperty("problems").EnumerateArray().ToList();
        Assert.Equal(numbers, problems.Select(p => p.GetProperty("number").GetInt32()));
        Assert.All(problems, p => Assert.Equal("#/password", p.GetProperty("pointer").GetString()));
        Assert.Equal(0, await CountAsync(username));
    }

    [Fact]
    public async Task TooLongUsernameIs400AndCreatesNothing()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var username = new string('u', AccountColumns.Username + 1);

        var response = await PostAsync(client, username, NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await CountAsync(username[..AccountColumns.Username]));
    }

    [Fact]
    public async Task BrokenUsernameAndPasswordAre400TogetherAndCreateNothing()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);

        var response = await PostAsync(client, "ab", "sh0rt");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        Assert.Equal(
            [(51050, "#/username"), (51051, "#/password")],
            problem
                .RootElement.GetProperty("problems")
                .EnumerateArray()
                .Select(p => (p.GetProperty("number").GetInt32(), p.GetProperty("pointer").GetString()))
        );
        Assert.Equal(0, await CountAsync("ab"));
    }

    [Fact]
    public async Task UsernameIsKeptInLowerCaseAndSignsInInAnyCase()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var username = TestAccounts.NewUsername("lower");

        var response = await PostAsync(client, username.ToUpperInvariant(), NewPassword);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(username, (await response.Content.ReadFromJsonAsync<CreateAccount.Response>(Ct))!.Username);
        using var newcomer = api.Client();
        var signIn = await newcomer.PostAsJsonAsync(
            ApiEndpoints.Auth.SignIn,
            new SignIn.Request(username.ToUpperInvariant(), NewPassword),
            Ct
        );
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
    }

    [Fact]
    public async Task CallLogKeepsNeitherThePasswordNorItsHash()
    {
        using var client = await api.SignedInClientAsync(Ct, AccountRole.Owner);
        var username = TestAccounts.NewUsername("logged");
        Assert.Equal(HttpStatusCode.Created, (await PostAsync(client, username, NewPassword)).StatusCode);

        var hash = await api.QuerySingleAsync<string>(
            "SELECT password_hash FROM app.accounts WHERE username = @username",
            new { username }
        );
        var parameters = await api.QuerySingleAsync<string>(
            """
            SELECT TOP (1) parameters FROM audit.call_log
            WHERE procedure_name = N'app.accounts_create' AND parameters LIKE N'%' + @username + N'%'
            ORDER BY id DESC
            """,
            new { username }
        );
        Assert.DoesNotContain(hash, parameters);
        Assert.DoesNotContain(NewPassword, parameters);
    }
}
