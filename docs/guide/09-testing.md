# 9. Testing

The tests in `tests/Punchcard.Tests` run against a real SQL Server built from the changelog, never against a mock: the
rules are in the database, so a mock would test nothing. The step list is [the test recipe](../dev/testing.md).

## One container per run

`tests/Punchcard.Tests/Infrastructure/ApiFactory.cs` starts, once per `dotnet test`:

1. a SQL Server container from the same image as compose and Aspire:

   ```csharp
   _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/azure-sql-db-server:latest")
       // WithPassword, not MSSQL_SA_PASSWORD: the builder's readiness check (sqlcmd) logs in with this password.
       .WithPassword(Password)
       .WithNetwork(_network)
       .WithNetworkAliases("mssql")
       .WithEnvironment("MSSQL_MEMORY_LIMIT_MB", "4096")
       .WithEnvironment("TZ", "Europe/Warsaw")
       .Build();
   ```

2. the database `punchcard`;
3. Liquibase, from an image built from `db/Dockerfile`, which runs the whole changelog. If one file is broken, every test
   fails at the start, and the error carries Liquibase's output (`Liquibase update failed (1): ...`);
4. the API itself in memory (`WebApplicationFactory<Program>`), pointed at that database.

You need Docker running, nothing else: no local database, no `sql.env`. Each run starts from an empty database, so the
tests always see the SQL files as they are on disk, migrate or not.

A test class that needs the database joins the collection and takes the factory:

```csharp
[Collection(ApiCollection.Name)]
public sealed class ChangeProjectTest(ApiFactory api)
```

## The database is shared

All tests of a run use **one** database, so:

- **Never count all rows of a table**, and never expect a table to be empty. Another test has written to it.
- **Make your own data with unique names** and assert only on it. `TestAccounts.NewUsername("prefix")`
  (`tests/Punchcard.Tests/Infrastructure/TestAccounts.cs`) gives a username with a GUID in it; `ProjectTests.NewCode`
  gives a unique project code.
- **A test that needs a global state** ("this is the last active owner") changes it inside a transaction, calls the
  procedure on the same connection, and rolls back, so no other test ever sees the state.
  `tests/Punchcard.Tests/Accounts/AccountRoleRemoveTest.cs`:

  ```csharp
  await using var db = new SqlConnection(api.ConnectionString);
  await db.OpenAsync(Ct);
  await using var transaction = (SqlTransaction)await db.BeginTransactionAsync(Ct);
  // Only lastOwner is an active owner: every other owner loses the role, blockedOwner keeps it but is blocked.
  await db.ExecuteAsync(
      """
      DELETE app.account_roles WHERE role = 'owner' AND account_id NOT IN (@lastOwner, @blockedOwner);
      UPDATE app.accounts SET status = 'blocked' WHERE id = @blockedOwner;
      """,
      new { lastOwner, blockedOwner },
      transaction
  );

  var refused = await Assert.ThrowsAsync<SqlException>(() =>
      db.ExecuteAsync(
          "app.account_role_remove",
          ...
          transaction,
          commandType: System.Data.CommandType.StoredProcedure
      )
  );

  Assert.Equal(51905, refused.Number);
  await transaction.RollbackAsync(Ct);
  ```

## Over HTTP or the procedure straight

Most tests go **over HTTP**, as the client does: they check the status, `problems[0].number`, the effect in the database,
the capability (403, 51300) and the session (401). `tests/Punchcard.Tests/Features/Projects/ChangeProjectTest.cs`
renames, re-dates and re-plans a project, each twice, and checks that the repeat wrote nothing:

```csharp
var responses = new[]
{
    await RenameAsync(client, code.ToLowerInvariant(), "Mobile app"),
    await RenameAsync(client, code, "Mobile app"),
    await DatesAsync(client, code, StartsOn, endsOn),
    await DatesAsync(client, code, StartsOn, endsOn),
    await PlannedAsync(client, code, 900),
    await PlannedAsync(client, code, 900),
};

Assert.All(responses, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
...
Assert.Equal(3, await api.UpdatesAsync(code));
```

Some rules cannot be reached over HTTP, because the API refuses first or because the data would take many requests to
build. Those are tested **at the procedure level**, in `tests/Punchcard.Tests/<Area>/`:

- through `DbSession`, as the system account, with the procedure's record; `tests/Punchcard.Tests/Projects/ProjectProceduresTest.cs`
  walks every status change of a project this way:

  ```csharp
  private Task<T> CallAsync<T>(IProcedure<T> procedure) =>
      api.Services.GetRequiredService<IServiceScopeFactory>().RunAsync((db, _) => db.CallAsync(procedure, Ct), Ct);
  ```

- or straight on a connection, past the API and `DbSession`, as the global-state test above, or with the helper
  `api.ProcedureAsync(procedure, accountId, args)` (`tests/Punchcard.Tests/Infrastructure/Procedures.cs`), which returns
  `""` for success, the problems as `"51044#/comment"`, or the number that was thrown. It always sets `user_id` itself.

`tests/Punchcard.Tests/Features/Hours/SaveWeekTest.cs` is the largest example over HTTP: rounds of problems with
pointers, row versions and conflicts of a week of hours.

## Running them

From `tests/Punchcard.Tests`:

```bash
dotnet test                                                                      # everything
dotnet test -- --filter-class 'Punchcard.Tests.Projects.ProjectProceduresTest'   # one class
dotnet test -- --filter-class 'Punchcard.Tests.Features.Projects.ChangeProjectTest' --filter-class 'Punchcard.Tests.Accounts.AccountRoleRemoveTest'
dotnet test -- --filter-method '*ChangeProjectTest.EachChange*'                  # one test, with wildcards
```

The `--` passes the options to the test platform (xUnit v3 on Microsoft.Testing.Platform), not to `dotnet test`. The
first run builds the Liquibase image and takes longer; later runs reuse it.

---
Previous: [8. An exercise from scratch](08-exercise-from-scratch.md) · [Contents](README.md) · Next: [10. Checklist and pitfalls](10-checklist-and-pitfalls.md)
