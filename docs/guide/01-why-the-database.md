# 1. Why the logic lives in the database

## What goes where

In Punchcard **every rule about data is checked in SQL Server**. Every write is a stored procedure, every read is a view
or a table function in schema `app`. The API (`src/Punchcard.Api`) receives the request, finds out who is signed in,
calls the procedure and turns its answer into HTTP.

Why: a rule written once, next to the data, holds for every caller. The API, the seed (`src/Punchcard.Api/Seed`) and the
tests call the same procedures, so nobody can skip a rule by writing to a table from another place. Checks that look at
stored data ("is this the last owner?", "does an assignment cover this day?") are also safe only where the data is
locked, and that is inside the database, in the same transaction as the write (chapter 5).

.NET does only what the database cannot do:

- **Passwords.** The database never sees a password. The API hashes it with BCrypt and checks the password rules
  (`src/Punchcard.Api/Security/PasswordRules.cs`), and passes only the hash to the procedure.
- **Checks a parameter would hide.** A role code longer than its column would be cut by the parameter before the
  procedure sees it, so the API checks it first, with the same error number as the procedure.
- **Sessions.** The cookie holds a random key; the database keeps only its SHA-256 (`app.sessions`).

The two schemas:

- `app`: the domain. Tables, procedures, views, functions.
- `audit`: `change_log` (whole rows before and after every change), `call_log` (every procedure call) and
  `sign_in_log` (every sign-in attempt).

## The way of one write

Take renaming a project, `PUT /api/projects/{code}/name`. These are the pieces, in the order a request meets them:

1. **The slice** `src/Punchcard.Api/Features/Projects/ChangeProject.cs`, class `RenameProject`: the endpoint, the
   capability check and the handler.

   ```csharp
   internal sealed class Handler(DbSession db) : ICommandHandler<Command, bool>
   {
       public async ValueTask<bool> Handle(Command command, CancellationToken ct) =>
           await db.CallAsync(new ProjectRename(ProjectCode.OfRoute(command.Code), command.Name.Trim()), ct);
   }
   ```

2. **The record** of the procedure, `src/Punchcard.Api/Features/Projects/ProjectProcedures.cs`: its name, parameters with
   their SQL types and lengths, and how to read its result.

   ```csharp
   public sealed record ProjectRename(string Code, string ProjectName) : IProcedure<bool>
   {
       public string Name => "app.project_rename";

       public DynamicParameters Parameters() =>
           new DynamicParameters()
               .Code("code", Code, ProjectColumns.Code)
               .Text("name", ProjectName, ProjectColumns.Name)
               .Output("changed", DbType.Boolean);

       public bool Result(DynamicParameters output) => output.Get<bool>("changed");
   }
   ```

3. **`DbSession`**, `src/Punchcard.Api/Persistence/DbSession.cs`: opens the connection and the transaction on the first
   call, adds `@user_id` from the session and `@problems`, calls the procedure, turns a refusal into `RefusedException`
   and writes `audit.call_log`.

   ```csharp
   // Who acts always comes from the session here, so no handler can pass somebody else.
   parameters.Id("user_id", person.UserId);
   parameters.Add("problems", dbType: DbType.String, direction: ParameterDirection.Output, size: -1);
   ```

4. **The procedure** `db/changelog/04-projects/app.project_rename.procedure.sql` checks the rules and updates the row,
   writing `changed_by = @user_id` (all of it in [chapter 5](05-write-procedures.md)).

5. **The audit trigger** `db/changelog/04-projects/app.tr_projects_audit.trigger.sql` fires on the update and writes the
   old and the new row to `audit.change_log` ([chapter 7](07-audit-and-call-log.md)).

6. **The transaction** is committed by Mediator's `TransactionBehavior` after the handler returns. If anything threw,
   nothing stays, except the call log, which is written on its own connection so that refusals stay too.

```mermaid
sequenceDiagram
    participant C as Client
    participant S as Slice RenameProject
    participant D as DbSession
    participant P as app.project_rename
    participant T as tr_projects_audit
    participant A as audit tables
    C->>S: PUT /api/projects/PRJ-07/name
    S->>D: CallAsync with ProjectRename
    D->>P: EXEC with user_id and problems
    P->>P: check rules and lock the row
    P->>T: UPDATE app.projects
    T->>A: insert into audit.change_log
    P-->>D: changed and problems
    D->>A: insert into audit.call_log
    D-->>S: true or RefusedException
    S-->>C: 204 or ProblemDetails
```

## What a refusal looks like

A procedure refuses in one of two ways (both in [chapter 5](05-write-procedures.md)):

- **Invalid data**: it fills `@problems` with a JSON list and returns. `DbSession` turns the list into one
  `RefusedException`, and the client gets 400 with every problem at once.
- **Not allowed, not found, a conflict**: it `THROW`s a number. The number's range decides the status
  (`src/Punchcard.Api/Errors/RefusedException.cs`): 51300–51399 is 403, 51400–51499 is 404, 51900–51999 is 409. A number
  outside 51000–51999 is not a refusal but a programming error, and the client gets 500.

Every number is listed in [db/errors.md](../../db/errors.md). The client sees it in `problems[0].number` of the
ProblemDetails.

---
[Contents](README.md) · Next: [2. The environment](02-environment.md)
