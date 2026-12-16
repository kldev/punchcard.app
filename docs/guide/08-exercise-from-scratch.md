# 8. An exercise from scratch

> **This is an exercise. None of its code is in the repository.** It was written and run on a branch that was deleted
> afterwards: the tests below passed, and this chapter shows exactly the code that passed. Do it yourself on a branch
> of your own, and throw the branch away when you are done.

The operation: **end an assignment today.** Today a manager ends an assignment by changing its dates
(`PUT /api/assignments/{id}/dates`) and has to type today's date. The exercise adds one button's worth of API:
`POST /api/assignments/{id}/end`. It goes through every step of [the write recipe](../dev/write-operation.md):

1. the rule and its numbers;
2. the file, from the generator;
3. the procedure;
4. the number in `db/errors.md`;
5. the record of the procedure;
6. the slice and its route;
7. the tests;
8. migrate and run.

## 1. The rule and its numbers

Write the rule down before any code, with the place it comes from and every way it can refuse.

- An assignment's last day becomes today, the company's day (`app.company_today`, [chapter 5](05-write-procedures.md#today)).
- One that ends today or earlier already: nothing changes, and that is not an error (a repeat; `@ended = 0`).
- One that would end later: shortened to today. Can hours be in the way, as when shortening through `/dates` (51026)?
  No: nobody records hours on a future day (51004), so after today there are none.
- One that **starts after today** cannot end today: its last day would be before its first. That is invalid data the
  person can act on ("change its dates or delete it"), so 400 in `@problems`.
- An assignment that does not exist: 404, the existing **51402**. One of a closed project: 409, the existing **51912**,
  as for every change of a closed project's assignments.
- Who may: the same as for changing dates, the capability `manage_assignments` (manager, owner); anyone else 403
  (51300), checked by the endpoint.

The new refusal needs a number. Invalid data of assignments is in the 5102x block of [db/errors.md](../../db/errors.md),
and the next free one is **51029**.

## 2. The file

```bash
db/scripts/new-sql.sh assignments procedure assignment_end "ends an open assignment today"
```

writes `db/changelog/05-assignments/app.assignment_end.procedure.sql` with the header and the frame
([chapter 3](03-layout-and-liquibase.md#never-name-a-file-by-hand) shows it).

## 3. The procedure

The whole file, as it passed the tests:

```sql
--liquibase formatted sql

--changeset developer:app.assignment_end runOnChange:true splitStatements:false
--comment: ends an open assignment today

-- Ends an assignment today, the company's day (app.company_today): its last day becomes today. Ending one that ends
-- today or earlier changes nothing (@ended = 0); one that would end later is shortened to today, which no hours stand
-- in the way of, because nobody records hours for a future day (51004). Refused: an assignment that does not exist
-- (51402), one of a closed project (51912), one that starts after today (51029: change its dates or delete it).
CREATE OR ALTER PROCEDURE app.assignment_end
    @user_id bigint,
    @assignment_id bigint,
    @ended bit = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    DECLARE @today date = (SELECT today FROM app.company_today());

    -- Locked: a parallel change of the dates waits for this one, and then sees the new last day.
    DECLARE @project_id bigint, @starts_on date, @ends_on date;
    SELECT @project_id = project_id, @starts_on = starts_on, @ends_on = ends_on
    FROM app.assignments WITH (UPDLOCK, HOLDLOCK) WHERE id = @assignment_id;
    IF @project_id IS NULL
        THROW 51402, N'The assignment does not exist.', 1;

    IF (SELECT status FROM app.projects WITH (UPDLOCK, HOLDLOCK) WHERE id = @project_id) = 'closed'
        THROW 51912, N'A closed project does not change.', 1;

    SET @problems = (
        SELECT 51029 AS number, NULL AS pointer,
               CONCAT(N'The assignment starts on ', CONVERT(char(10), @starts_on, 23),
                      N', after today: change its dates or delete it.') AS detail
        WHERE @starts_on > @today
        FOR JSON PATH
    );
    IF @problems IS NOT NULL
        RETURN;

    UPDATE app.assignments
    SET ends_on = @today, changed_by = @user_id, changed_at = SYSUTCDATETIME()
    WHERE id = @assignment_id AND (ends_on IS NULL OR ends_on > @today);

    SET @ended = CAST(@@ROWCOUNT AS bit);
    SET @problems = NULL;
END;
```

What each part is for:

- The comment says the rule, what a repeat does, and every number in the order of the code.
- `@ended bit = NULL OUTPUT` before `@problems`: the result of the call; `@problems` stays last.
- `@today` from `app.company_today()`, never `GETDATE()`.
- The assignment row is read `WITH (UPDLOCK, HOLDLOCK)`: a change of its dates at the same moment waits, and then sees
  the new last day. The project's status is read with the same hints, so nobody closes the project between the check
  and the update. The order (assignment, then project) is the one the other assignment procedures use.
- 51402 and 51912 are `THROW`s: there is nothing to correct in a form.
- 51029 is invalid data: `@problems` and `RETURN`. `pointer` is NULL because the problem is not about a field of a
  request; the request has no body.
- The `UPDATE` has its repeat rule in the `WHERE`: only a row that is open or ends later changes, so ending twice writes
  one audit entry, not two, and `@@ROWCOUNT` says whether anything changed.
- `changed_by = @user_id, changed_at = SYSUTCDATETIME()`: the audit trigger of `app.assignments` records who ended it.

## 4. The number in `db/errors.md`

One row in the block of assignments, in the format of the others:

```markdown
| 51029  | `app.assignment_end` | | An assignment that starts after today is not ended today: change its dates or delete it. | 400 |
```

51402 and 51912 already have rows; add `app.assignment_end` to their list of procedures as well.

## 5. The record

In `src/Punchcard.Api/Features/Assignments/AssignmentProcedures.cs`, beside the other assignment procedures:

```csharp
/// <summary>app.assignment_end: ends an assignment today; false when it ended today or earlier already.</summary>
public sealed record AssignmentEnd(long AssignmentId) : IProcedure<bool>
{
    public string Name => "app.assignment_end";

    public DynamicParameters Parameters() =>
        new DynamicParameters().Id("assignment_id", AssignmentId).Output("ended", DbType.Boolean);

    public bool Result(DynamicParameters output) => output.Get<bool>("ended");
}
```

No `user_id`, no `problems`: `DbSession` adds them.

## 6. The slice and its route

The route constants, in `src/Punchcard.Api/Common/ApiEndpoints.cs` inside `Assignments`, with an `...Of` method for the
tests:

```csharp
public const string End = Base + "/assignments/{id:long}/end";

public static string EndOf(long id) => $"{Base}/assignments/{id}/end";
```

The slice, a new file `src/Punchcard.Api/Features/Assignments/EndAssignment.cs`:

```csharp
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Punchcard.Api.Common;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;

namespace Punchcard.Api.Features.Assignments;

/// <summary>
/// POST /api/assignments/{id}/end: a manager or an owner ends an assignment today; 200 with whether it changed (false:
/// it ended today or earlier already). Refused: one that starts after today (400, 51029), one that does not exist (404,
/// 51402), one of a closed project (409, 51912); anyone else gets 403 (51300).
/// </summary>
public static class EndAssignment
{
    public sealed record Response(bool Ended);

    public sealed record Command(long Id) : ICommand<bool>;

    internal static void Map(RouteGroupBuilder group) =>
        group
            .MapPost(ApiEndpoints.Assignments.End, Endpoint)
            .RequireCapability(Capability.ManageAssignments)
            .WithName(nameof(EndAssignment))
            .WithSummary("End an assignment today");

    private static async Task<Ok<Response>> Endpoint(long id, ISender sender, CancellationToken ct) =>
        TypedResults.Ok(new Response(await sender.Send(new Command(id), ct)));

    /// <summary>Runs in the transaction of TransactionBehavior.</summary>
    internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
    {
        public async ValueTask<bool> Handle(Command command, CancellationToken ct) =>
            await db.CallAsync(new AssignmentEnd(command.Id), ct);
    }
}
```

- `RequireCapability(Capability.ManageAssignments)`: the endpoint checks a capability, never a role; 403 with 51300
  for anyone without it.
- The handler only calls the procedure. The transaction comes from `TransactionBehavior`; the refusals need no code,
  `GlobalExceptionHandler` turns them into ProblemDetails with the status of their range.
- 200 with `{ "ended": true|false }` rather than 204: the page can say "it had ended already".

And one line in the area's endpoint group, `src/Punchcard.Api/Features/Assignments/AssignmentsEndpoints.cs`:

```csharp
DeleteAssignment.Map(group);
EndAssignment.Map(group);
```

## 7. The tests

A new file `tests/Punchcard.Tests/Features/Assignments/EndAssignmentTest.cs`. It makes its own project and employee
for every test, with unique names, because the database is shared ([chapter 9](09-testing.md)):

```csharp
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Punchcard.Api.Common;
using Punchcard.Api.Features.Assignments;
using Punchcard.Api.Features.Projects;
using Punchcard.Api.Persistence;
using Punchcard.Api.Security;
using Punchcard.Tests.Features.Projects;
using Punchcard.Tests.Infrastructure;

namespace Punchcard.Tests.Features.Assignments;

/// <summary>POST /api/assignments/{id}/end, and app.assignment_end called straight.</summary>
[Collection(ApiCollection.Name)]
public sealed class EndAssignmentTest(ApiFactory api)
{
    private static readonly DateOnly Today = CompanyCalendar.Today(TimeProvider.System);

    private Task<T> CallAsync<T>(IProcedure<T> procedure) =>
        api.Services.GetRequiredService<IServiceScopeFactory>().RunAsync((db, _) => db.CallAsync(procedure, Ct), Ct);

    /// <summary>A new employee assigned to a new project from the day; the assignment's id.</summary>
    private async Task<long> AssignmentAsync(DateOnly from, DateOnly? to = null)
    {
        var code = ProjectTests.NewCode("E");
        await CallAsync(new ProjectCreate(code, "End", from.AddDays(-1)));
        var employeeId = await api.CreateEmployeeAsync(TestAccounts.NewUsername("end"), Ct);
        return await CallAsync(new AssignmentCreate(employeeId, code, from, to));
    }

    private Task<DateOnly?> EndsOnAsync(long id) =>
        api.QuerySingleAsync<DateOnly?>("SELECT ends_on FROM app.assignments WHERE id = @id", new { id });

    private static async Task<(HttpStatusCode, bool?)> EndAsync(HttpClient client, long id)
    {
        var response = await client.PostAsync(ApiEndpoints.Assignments.EndOf(id), null, Ct);
        return (
            response.StatusCode,
            response.IsSuccessStatusCode
                ? (await response.Content.ReadFromJsonAsync<EndAssignment.Response>(Ct))!.Ended
                : null
        );
    }

    [Fact]
    public async Task AnOpenAssignmentEndsTodayAndASecondEndChangesNothing()
    {
        using var manager = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var id = await AssignmentAsync(Today.AddDays(-30));

        var first = await EndAsync(manager, id);
        var second = await EndAsync(manager, id);

        Assert.Equal((HttpStatusCode.OK, (bool?)true), first);
        Assert.Equal((HttpStatusCode.OK, (bool?)false), second);
        Assert.Equal(Today, await EndsOnAsync(id));
    }

    [Fact]
    public async Task OneThatWouldEndLaterIsShortenedOneThatEndedEarlierStays()
    {
        using var manager = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        var later = await AssignmentAsync(Today.AddDays(-30), Today.AddDays(30));
        var earlier = await AssignmentAsync(Today.AddDays(-30), Today.AddDays(-5));

        Assert.Equal((HttpStatusCode.OK, (bool?)true), await EndAsync(manager, later));
        Assert.Equal((HttpStatusCode.OK, (bool?)false), await EndAsync(manager, earlier));
        Assert.Equal(Today, await EndsOnAsync(later));
        Assert.Equal(Today.AddDays(-5), await EndsOnAsync(earlier));
    }

    [Fact]
    public async Task RefusedWithTheRightNumber()
    {
        using var manager = await api.SignedInClientAsync(Ct, AccountRole.Manager);
        using var employee = await api.SignedInClientAsync(Ct);
        var future = await AssignmentAsync(Today.AddDays(10));
        var open = await AssignmentAsync(Today.AddDays(-30));

        var starts = await manager.PostAsync(ApiEndpoints.Assignments.EndOf(future), null, Ct);
        var missing = await manager.PostAsync(ApiEndpoints.Assignments.EndOf(long.MaxValue), null, Ct);
        var forbidden = await employee.PostAsync(ApiEndpoints.Assignments.EndOf(open), null, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, starts.StatusCode);
        Assert.Equal("51029", await ProjectTests.ProblemsAsync(starts));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("51402", await ProjectTests.ProblemsAsync(missing));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal("51300", await ProjectTests.ProblemsAsync(forbidden));
        Assert.Null(await EndsOnAsync(open));
    }

    [Fact]
    public async Task TheProcedureWritesWhoEndedIt()
    {
        var id = await AssignmentAsync(Today.AddDays(-30));
        var systemId = await api.SystemAccountIdAsync();
        var ended = await api.ProcedureAsync("app.assignment_end", systemId, new { assignment_id = id });

        Assert.Equal("", ended);
        Assert.Equal(
            systemId,
            await api.QuerySingleAsync<long>("SELECT changed_by FROM app.assignments WHERE id = @id", new { id })
        );
    }
}
```

What they cover, as [the test recipe](../dev/testing.md) asks:

- the happy path and its effect in the database, and a repeat that changes nothing;
- both sides of the repeat rule: one that would end later, one that ended before;
- every refusal with its status and number, and that nothing was written after one (`Assert.Null(... open)`);
- the capability (403, 51300);
- at the procedure level, past the API: `changed_by` is the account that called it.

## 8. Migrate and run

```bash
./start.sh migrate                     # the local database gets the new procedure
cd tests/Punchcard.Tests
dotnet test -- --filter-class 'Punchcard.Tests.Features.Assignments.EndAssignmentTest'
dotnet test                            # everything, before a commit
dotnet csharpier format .              # from the repository root
```

When the exercise ran, the four tests of the class passed, and so did the whole suite (355 tests at the time).

One thing went wrong on the way, and it is worth knowing: a first version of the last test also called the procedure
with `@user_id` NULL through the helper `api.ProcedureAsync`, expecting 50001. The helper always sets `user_id` itself,
so the NULL never arrived and the test failed. A test of 50001 needs a call of its own on a `SqlConnection`.

---
Previous: [7. Audit and the call log](07-audit-and-call-log.md) · [Contents](README.md) · Next: [9. Testing](09-testing.md)
