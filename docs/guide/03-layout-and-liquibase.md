# 3. Layout and Liquibase

The database is built by Liquibase from files in `db/`. Nobody changes the schema by hand, in any database: a table,
view or procedure that is not in a file does not exist for the tests, for Aspire or for the next developer.

## A folder per module, a file per object

`db/changelog/` has one folder per module, `<nn>-<module>`, and a module matches an area of the API
(`src/Punchcard.Api/Features/<Area>`):

| Folder | What |
|---|---|
| `00-core` | the schemas, the audit tables and routines, the company's calendar (`app.company_today`) |
| `01-employees` | employees and supervisors |
| `02-accounts` | accounts, roles, passwords, the seed's account lists |
| `03-auth` | sessions, sign-in, acting as somebody |
| `04-projects` | projects |
| `05-assignments` | who works on which project, and when |
| `06-hours` | hours entries and saving a week |
| `07-months` | months, their statuses and comments |
| `08-reports` | reads only |

Every object lives in one file, and the file name says what it is:

| File name | Example | Runs |
|---|---|---|
| `<nn>-<schema>.<table>.table.sql` | `04-projects/01-app.projects.table.sql` | once |
| `<schema>.<name>.function.sql` | `00-core/app.company_today.function.sql` | on every change |
| `<schema>.<name>.view.sql` | `03-auth/app.sign_in_history.view.sql` | on every change |
| `<schema>.<name>.procedure.sql` | `04-projects/app.project_rename.procedure.sql` | on every change |
| `<schema>.<name>.trigger.sql` | `04-projects/app.tr_projects_audit.trigger.sql` | on every change |
| `<nn>-<name>.data.sql` | `02-accounts/01-system-account.data.sql` | once |

"Once" and "on every change" is the difference that matters:

- A function, view, procedure or trigger is a **`runOnChange`** changeset written with `CREATE OR ALTER`. You edit the
  file in place; Liquibase sees that its checksum changed and runs it again, which replaces the object. The file always
  holds the whole current object, so `git log -p` of one file is the history of one procedure.
- A table or data file runs **once**. Liquibase remembers its checksum in `DATABASECHANGELOG` and refuses to go on if
  the file changes later (see [When to reset](#when-to-reset)).

## The phases of the changelog

`db/changelog.yaml` does not list files. It includes the folder six times, each time with another ending:

```yaml
databaseChangeLog:
  - includeAll:
      path: changelog/
      relativeToChangelogFile: true
      endsWithFilter: .table.sql
      errorIfMissingOrEmpty: true
  - includeAll:
      path: changelog/
      relativeToChangelogFile: true
      endsWithFilter: .function.sql
      errorIfMissingOrEmpty: true
  ...
```

So the order is: all tables of every module, then all functions, views, procedures, triggers, and data last. Within one
phase the files run in path order, which is why tables carry a number (`01-app.projects`): a foreign key needs its table
first.

What follows from it:

- A view or a procedure may use a table of **any** module, even a later one: every table exists before the first view.
  `app.assignment_problems` (in `05-assignments`) reads `app.projects` and `app.employees` without caring about order.
- A procedure may call a function of any module, because functions come first.
- A trigger may call a procedure (the audit triggers call `audit.change_record`).
- Data runs when every procedure exists, so a data file may `EXEC` one.

## The header of a file

Every file is a Liquibase *formatted SQL* changelog with one changeset. This is the generated head of a procedure:

```sql
--liquibase formatted sql

--changeset developer:app.project_rename runOnChange:true splitStatements:false
--comment: project_rename (procedure)
```

- The changeset id is the file name without its kind: `app.project_rename`, `01-app.projects`.
- `splitStatements:false`: the whole file goes to SQL Server as **one batch**. That is what a procedure needs, since a
  `CREATE PROCEDURE` must be the only statement of its batch, and it is why there is **no `GO`** in any file. `GO` is
  not T-SQL but a command of SSMS and `sqlcmd`; SQL Server itself answers `Incorrect syntax near 'GO'.`
- Statements that must be alone in their batch, such as `CREATE SCHEMA`, go through `EXEC`, as in
  `db/changelog/00-core/01-schemas.table.sql`:

  ```sql
  -- EXEC: CREATE SCHEMA must be the only statement of its batch, and this changeset is one batch.
  IF SCHEMA_ID(N'app') IS NULL
      EXEC (N'CREATE SCHEMA app');
  ```

- Liquibase reads lines that start with `--` followed by one of its words as instructions. A comment line of yours
  that starts with `-- comment`, `-- changeset` or `-- rollback` fails the file with
  `Unexpected formatting in formatted changelog ... at line N`. Start the sentence with another word.

## Never name a file by hand

`db/scripts/new-sql.sh` writes the file: the right folder, the right name, the header and a frame of the object. On
Windows without bash, `db/powershell/New-Sql.ps1` writes the same file byte for byte.

```bash
db/scripts/new-sql.sh [module] [table|function|view|procedure|audit|data] [name] [comment] [--dev]
```

Every argument you leave out is asked for. For example:

```bash
db/scripts/new-sql.sh assignments procedure assignment_end "ends an open assignment today"
```

writes `db/changelog/05-assignments/app.assignment_end.procedure.sql`:

```sql
--liquibase formatted sql

--changeset developer:app.assignment_end runOnChange:true splitStatements:false
--comment: ends an open assignment today

CREATE OR ALTER PROCEDURE app.assignment_end
    @user_id bigint,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    SET @problems = NULL;
END;
```

(This procedure is the exercise of [chapter 8](08-exercise-from-scratch.md); it is not in the repository.)

- `module`: an existing one, `assignments` or `05-assignments`, or a new name, which gets the next number.
- `audit <table>` writes the audit trigger of a table ([chapter 7](07-audit-and-call-log.md)).
- `data ... --dev` marks the changeset `context:dev`, for local development only.

## After a change

| You changed | Then |
|---|---|
| a function, view, procedure or trigger | `./start.sh migrate` (Aspire applies the changelog on every start) |
| a new file of any kind | `./start.sh migrate` |
| a table or a data file that has run | `./start.sh reset`, then `./start.sh` |
| anything | the tests build a fresh database on every run, so `dotnet test` always sees the files as they are |

## When to reset

There is no production yet, so **a table is changed in its own file, in place**: the whole shape of a table stays in
one place. The local databases built from the old file then have to go: `./start.sh reset` (compose) or
`./start.sh aspire-reset`. Say so in the commit and the pull request, so others reset too.

If you forget, the next `./start.sh migrate` stops before running anything:

```text
ERROR: Exception Primary Class:  ValidationFailedException
ERROR: Exception Primary Reason:  Validation Failed:
     1 changesets check sum
          changelog/04-projects/01-app.projects.table.sql::01-app.projects::developer was: 9:001b0b2c8dec0eab10dabdd99bfb0f2c but is now: 9:34018eb6a301b26fd65a702875e82031
```

The fix is the reset, never editing `DATABASECHANGELOG`. After production, a change of a table will be a new numbered
file in its module (`02-app.projects...table.sql` with an `ALTER TABLE`), and the old file will stay as it is.

---
Previous: [2. The environment](02-environment.md) · [Contents](README.md) · Next: [4. Tables](04-tables.md)
