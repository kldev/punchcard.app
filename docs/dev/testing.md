# Recipe: tests

`tests/Punchcard.Tests`, xUnit v3 on Microsoft.Testing.Platform. Run one class:
`dotnet test -- --filter-class 'Punchcard.Tests.<Folder>.<Class>'` from the test project's folder.

## The database

- `Infrastructure/ApiFactory.cs` starts one SQL Server container per run (the same image as compose and Aspire), creates
  the database and runs Liquibase from `db/Dockerfile`. Every class that needs it is
  `[Collection(ApiCollection.Name)]` and takes `ApiFactory api`. The classes of the collection run one after another.
- **The database is shared** by every test of the run: never count all rows of a table or expect a table to be empty.
  Make your own data with unique names (`TestAccounts.NewUsername("prefix")`) and assert on it.
- A test that needs a global state (e.g. "no other active owner") changes it inside a transaction and rolls it back,
  calling the procedure on the same connection: `tests/Punchcard.Tests/Accounts/AccountRoleRemoveTest.cs`.

## Helpers (`Infrastructure/`)

| Helper | For |
|---|---|
| `api.CreateAccountAsync(username, ct)` | an account through `AccountsCreate` as the system account (password `TestAccounts.Password`) |
| `api.AddRoleAsync(id, role, ct)`, `api.RolesAsync(username)` | roles |
| `api.SignedInClientAsync(ct, roles...)` | a client signed in as a new account with those roles; sends its session cookie |
| `api.Client()` | a client over https (the cookie is Secure) without a session |
| `api.QuerySingleAsync<T>(sql, args)`, `api.QueryAsync<T>`, `api.ExecuteSqlAsync` | check or prepare rows directly |
| `Ct` | the test's cancellation token (`using static` in every test file, from the csproj) |

## What a feature's tests cover

- **Over HTTP** (`Features/<Area>/<Operation>Test.cs`): the happy path and its effect in the database; a repeat;
  every refusal with its status and `problems[0].number`; 400 with `errors` per invalid field; 403 51300 for each role
  that may not; 401 without a session; that nothing was written after a refusal.
- **At the procedure level** (`<Area>/<Procedure>Test.cs`, through `SystemAccount.RunAsync` / `DbSession`): rules that
  need special data, concurrency, the audit (`audit.change_log` row with `changed_by`).
- Things that need no database (password rules, `ToString` of a command) are plain unit tests without the collection.
- Read the response as the client does: `ReadFromJsonAsync<SliceResponse<X.Response>>`, problems with `JsonDocument`.
