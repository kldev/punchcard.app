# Recipe: a new write operation

A write is a stored procedure, a record that describes it, and a slice that calls it. The pattern to copy:
`app.account_role_add` → `AccountRoleAdd` → `AddAccountRole.cs` → `AccountRolesTest.cs`.

1. **Rule first.** Find the rule and its error number in `docs/domain.md` / `docs/domain-library.md`. A number that is
   not there: take a free one in the right range (51000–51299 invalid data, 513xx not allowed, 514xx not found, 519xx
   conflict) and say so.
2. **Procedure** — `db/scripts/new-sql.sh <module> procedure <name>` writes
   `db/changelog/<nn>-<module>/app.<name>.procedure.sql` with the header and the frame (`@user_id`, `@problems`);
   write the body. Edit the file later: it runs again. Model: `02-accounts/app.account_role_add.procedure.sql`.
   - Parameters: `@user_id bigint` first (`IF @user_id IS NULL THROW 50001`), the data, outputs, and
     `@problems nvarchar(max) = NULL OUTPUT` last.
   - Invalid data: set `@problems` (JSON `[{number, pointer, detail}]`, every problem found at once) and `RETURN`. Not
     allowed / not found / conflict: `THROW 51xxx`. Set `@problems = NULL` at the end of the happy path.
   - A check against current data that two calls could pass at once: lock what it reads (`WITH (UPDLOCK, HOLDLOCK)`),
     see the last-owner check in `02-accounts/app.account_role_remove.procedure.sql`.
   - Write `changed_by = @user_id` on every row you insert or update. Before a DELETE, update `changed_by` first: the
     audit of a deleted row takes it from that row.
   - Repeating the same call changes nothing and is not an error (return a bit like `@added`).
3. **Error numbers** — add every new number to `db/errors.md` (procedure, pointer, text, status).
4. **Record** — in `Features/<Area>/<Area>Procedures.cs`, a `sealed record : IProcedure<TResult>` with `Name`,
   `Parameters()` (helpers in `Persistence/ProcedureParameters.cs`: `Id`, `Code(name, value, length)`, `Text`,
   `Output`; lengths from constants such as `AccountColumns`, `AccountRole.Length`) and `Result(output)`. Never add
   `user_id`/`problems`: `DbSession` does.
5. **Slice** — `Features/<Area>/<Operation>.cs`, as `AddAccountRole.cs` / `CreateAccount.cs`:
   - `Command : ICommand<T>` and `Handler(DbSession db) : ICommandHandler`; the handler calls
     `db.CallAsync(new <Record>(...), ct)`. `TransactionBehavior` gives the transaction; no `BeginAsync` by hand.
   - Checks the database cannot make go in the handler before the call (passwords: `PasswordRules.Check`; a code that
     a parameter would cut: `AccountRole.EnsureKnown`). Throw `RefusedException` with the same numbers as the procedure.
   - Endpoint: `internal static void Map(RouteGroupBuilder group)`, route constant in `Common/ApiEndpoints.cs` (plus a
     `...Of(id)` method for tests), `.RequireCapability(Capability....)` when a capability is needed, `.WithName`, `.WithSummary`. Register it
     in the area's `IEndpointGroup` (`AccountsEndpoints.cs`).
   - Result: `TypedResults.Created` / `NoContent` / `Ok`; refusals need no code, `GlobalExceptionHandler` maps them.
6. **Tests** — see [testing.md](testing.md): over HTTP every refusal with its status and number, the happy path and a
   repeat, the role check (403 51300) and no session (401); a rule that needs global state at the procedure level.
