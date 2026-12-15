using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Punchcard.Api.Errors;
using Punchcard.Api.Features.Employees;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Employees;

/// <summary>The employee change procedures themselves: the rules a request through the API cannot reach.</summary>
[Collection(ApiCollection.Name)]
public sealed class EmployeeChangesTest(ApiFactory api)
{
    private Task<T> CallAsync<T>(IProcedure<T> procedure) =>
        api.Services.GetRequiredService<IServiceScopeFactory>().RunAsync((db, _) => db.CallAsync(procedure, Ct), Ct);

    [Fact]
    public async Task RenameRefusesABlankName()
    {
        var id = await api.CreateEmployeeAsync($"Blank {Guid.NewGuid():N}", Ct);

        var refused = await Assert.ThrowsAsync<RefusedException>(() => CallAsync(new EmployeeRename(id, "   ")));

        Assert.Equal(StatusCodes.Status400BadRequest, refused.Status);
        Assert.Equal([(51054, "#/name")], refused.Problems.Select(p => (p.Number, p.Pointer)));
    }

    [Fact]
    public async Task ALetterCaseIsAChangeOfTheName()
    {
        var name = $"case {Guid.NewGuid():N}";
        var id = await api.CreateEmployeeAsync(name, Ct);

        Assert.True(await CallAsync(new EmployeeRename(id, name.ToUpperInvariant())));
        Assert.False(await CallAsync(new EmployeeRename(id, name.ToUpperInvariant())));
    }

    [Fact]
    public async Task TheChangeIsAuditedWithWhoMadeIt()
    {
        var id = await api.CreateEmployeeAsync($"Audit {Guid.NewGuid():N}", Ct);
        var supervisor = await api.CreateEmployeeAsync($"Audit {Guid.NewGuid():N}", Ct);

        Assert.True(await CallAsync(new EmployeeSupervisorChange(id, supervisor)));

        Assert.Equal(
            await api.SystemAccountIdAsync(),
            await api.QuerySingleAsync<long>(
                """
                SELECT TOP (1) changed_by FROM audit.change_log
                WHERE table_name = 'app.employees' AND row_id = @id AND action = 'update' ORDER BY id DESC
                """,
                new { id }
            )
        );
    }
}
