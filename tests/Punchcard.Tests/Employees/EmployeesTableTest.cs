using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Punchcard.Api.Errors;
using Punchcard.Api.Features.Employees;
using Punchcard.Api.Security;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Employees;

/// <summary>The rules app.employees and app.accounts keep themselves, whatever writes to them.</summary>
[Collection(ApiCollection.Name)]
public sealed class EmployeesTableTest(ApiFactory api)
{
    [Fact]
    public async Task OnlyTheSystemAccountHasNoEmployee()
    {
        Assert.Equal(
            [SystemAccount.Username],
            await api.QueryAsync<string>("SELECT username FROM app.accounts WHERE employee_id IS NULL")
        );
    }

    [Fact]
    public async Task TheProcedureGivesEveryProblemAtOnce()
    {
        var from = new DateOnly(2026, 9, 28);

        var refused = await Assert.ThrowsAsync<RefusedException>(() =>
            api
                .Services.GetRequiredService<IServiceScopeFactory>()
                .RunAsync((db, _) => db.CallAsync(new EmployeeCreate("   ", from, from.AddDays(-1)), Ct), Ct)
        );

        Assert.Equal(StatusCodes.Status400BadRequest, refused.Status);
        Assert.Equal([(51054, "#/name"), (51054, "#/employedTo")], refused.Problems.Select(p => (p.Number, p.Pointer)));
    }

    [Fact]
    public async Task AnAccountWithoutAnEmployeeIsRefused()
    {
        var error = await Assert.ThrowsAsync<SqlException>(() =>
            api.ExecuteSqlAsync(
                "INSERT app.accounts (username, password_hash) VALUES (@username, 'x')",
                new { username = TestAccounts.NewUsername("nobody") }
            )
        );

        Assert.Contains("ck_accounts_employee", error.Message);
    }

    [Fact]
    public async Task NobodyIsTheirOwnSupervisor()
    {
        var id = await api.CreateEmployeeAsync(TestAccounts.NewUsername("self"), Ct);

        var error = await Assert.ThrowsAsync<SqlException>(() =>
            api.ExecuteSqlAsync("UPDATE app.employees SET supervisor_id = id WHERE id = @id", new { id })
        );

        Assert.Contains("ck_employees_not_own_supervisor", error.Message);
    }

    [Fact]
    public async Task EmploymentDoesNotEndBeforeItStarts()
    {
        var id = await api.CreateEmployeeAsync(TestAccounts.NewUsername("ended"), Ct);

        var error = await Assert.ThrowsAsync<SqlException>(() =>
            api.ExecuteSqlAsync(
                "UPDATE app.employees SET employed_to = DATEADD(day, -1, employed_from) WHERE id = @id",
                new { id }
            )
        );

        Assert.Contains("ck_employees_employment", error.Message);
    }
}
