using System.Data;
using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Assignments;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Features.Employees;
using Punchcard.Api.Features.Hours;
using Punchcard.Api.Features.Months;
using Punchcard.Api.Features.Projects;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Months;

/// <summary>A signed-in person with an account, an employee and an active project they are assigned to.</summary>
internal sealed record Person(HttpClient Client, long AccountId, long EmployeeId, string Code) : IDisposable
{
    public void Dispose() => Client.Dispose();
}

/// <summary>Helpers of the month tests: people with hours in a month that can be sent.</summary>
internal static class MonthTests
{
    /// <summary>The month before this one: past its last day, so it can be sent whenever the tests run.</summary>
    public static readonly DateOnly LastMonth = CompanyCalendar
        .MonthOf(CompanyCalendar.Today(TimeProvider.System))
        .AddMonths(-1);

    /// <summary>The 15th of last month: its whole week is in that month.</summary>
    public static readonly DateOnly Day = LastMonth.AddDays(14);

    public static Task<T> CallAsync<T>(this ApiFactory api, IProcedure<T> procedure) =>
        api.Services.GetRequiredService<IServiceScopeFactory>().RunAsync((db, _) => db.CallAsync(procedure, Ct), Ct);

    /// <summary>
    /// A new account with the roles given, signed in, assigned from the start of last month to a new active project.
    /// No supervisor: an owner decides about their months.
    /// </summary>
    public static async Task<Person> PersonAsync(this ApiFactory api, params string[] roles)
    {
        var username = TestAccounts.NewUsername("month");
        var accountId = await api.CreateAccountAsync(username, Ct);
        foreach (var role in roles)
            await api.AddRoleAsync(accountId, role, Ct);
        var employeeId = await api.QuerySingleAsync<long>(
            "SELECT employee_id FROM app.accounts WHERE id = @accountId",
            new { accountId }
        );

        var code = ProjectTests.NewCode("M");
        await api.CallAsync(new ProjectCreate(code, "Months", LastMonth));
        await api.CallAsync(new ProjectStatusChange(code, ProjectStatus.Active));
        await api.CallAsync(new AssignmentCreate(employeeId, code, LastMonth));

        var client = api.Client();
        (
            await client.PostAsJsonAsync(
                ApiEndpoints.Auth.SignIn,
                new SignIn.Request(username, TestAccounts.Password),
                Ct
            )
        ).EnsureSuccessStatusCode();
        return new Person(client, accountId, employeeId, code);
    }

    /// <summary>The person saves the hours of a day of their project through the API; the cell's new row version.</summary>
    public static async Task<byte[]> SaveHoursAsync(
        this Person person,
        decimal hours,
        DateOnly? day = null,
        byte[]? rowVersion = null
    )
    {
        var on = day ?? Day;
        var response = await person.Client.PutAsJsonAsync(
            ApiEndpoints.Hours.WeekOf(on),
            new SaveWeek.Request([new SaveWeek.CellInput(person.Code, on, hours, null, rowVersion)]),
            Ct
        );
        response.EnsureSuccessStatusCode();
        var saved = (await response.Content.ReadFromJsonAsync<SaveWeek.Response>(Ct))!;
        return saved.Cells.SingleOrDefault(c => c.Day == on)?.RowVersion ?? [];
    }

    /// <summary>The person's month as they read it.</summary>
    public static async Task<GetMyMonth.Response> MonthAsync(this Person person, DateOnly? month = null) =>
        (await person.Client.GetFromJsonAsync<GetMyMonth.Response>(ApiEndpoints.Months.MineOf(month ?? Day), Ct))!;

    /// <summary>
    /// A month procedure as the account, past the API: "" when it went through, otherwise its problems as
    /// "51040 51044#/comment", or the number it threw.
    /// </summary>
    public static async Task<string> ProcedureAsync(this ApiFactory api, string procedure, long accountId, object args)
    {
        var parameters = new DynamicParameters(args);
        parameters.Add("user_id", accountId, DbType.Int64);
        parameters.Add("problems", dbType: DbType.String, direction: ParameterDirection.Output, size: -1);
        await using var db = new SqlConnection(api.ConnectionString);
        try
        {
            await db.ExecuteAsync(procedure, parameters, commandType: CommandType.StoredProcedure);
        }
        catch (SqlException e)
        {
            return e.Number.ToString();
        }
        return parameters.Get<string?>("problems") is { } json
            ? string.Join(
                " ",
                JsonDocument
                    .Parse(json)
                    .RootElement.EnumerateArray()
                    .Select(p =>
                        $"{p.GetProperty("number").GetInt32()}{(p.TryGetProperty("pointer", out var pointer) ? pointer.GetString() : "")}"
                    )
            )
            : "";
    }

    /// <summary>The person sends their month with the version they read now; the new status and version.</summary>
    public static async Task<MonthActions.Response> SendMonthAsync(this Person person)
    {
        var response = await person.Client.PostAsJsonAsync(
            ApiEndpoints.Months.SendOf(Day),
            new MonthActions.Request((await person.MonthAsync()).RowVersion),
            Ct
        );
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MonthActions.Response>(Ct))!;
    }

    /// <summary>The supervisor of the person becomes the other one (null: nobody).</summary>
    public static Task SuperviseAsync(this ApiFactory api, Person person, Person? supervisor) =>
        api.CallAsync(new EmployeeSupervisorChange(person.EmployeeId, supervisor?.EmployeeId));

    /// <summary>A person with hours in last month, sent.</summary>
    public static async Task<Person> SentAsync(this ApiFactory api, Person? supervisor = null)
    {
        var person = await api.PersonAsync();
        if (supervisor is not null)
            await api.SuperviseAsync(person, supervisor);
        await person.SaveHoursAsync(8);
        await person.SendMonthAsync();
        return person;
    }

    /// <summary>A decision on the person's month (approve, return, reopen) through the API.</summary>
    public static Task<HttpResponseMessage> DecideAsync(
        this HttpClient client,
        string route,
        byte[]? rowVersion,
        string? comment = null
    ) => client.PostAsJsonAsync(route, new MonthActions.Request(rowVersion, comment), Ct);

    /// <summary>A decision procedure as the account, past the API, on the person's last month; as <see cref="ProcedureAsync"/>.</summary>
    public static Task<string> DecisionProcedureAsync(
        this ApiFactory api,
        string procedure,
        long accountId,
        Person person,
        byte[]? rowVersion,
        string? comment = null
    ) =>
        api.ProcedureAsync(
            procedure,
            accountId,
            new
            {
                employee_id = person.EmployeeId,
                month = LastMonth.ToDateTime(TimeOnly.MinValue),
                row_version = rowVersion,
                comment,
            }
        );
}
