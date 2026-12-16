using Microsoft.Extensions.DependencyInjection;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Assignments;
using Punchcard.Api.Features.Auth;
using Punchcard.Api.Features.Hours;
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
}
