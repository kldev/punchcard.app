# 2. The environment

## Starting the database

You need Docker and the .NET SDK from `global.json`. There are two ways to run the database; pick one.

**docker compose** (the database stays between runs, on `localhost:2443`):

```bash
./init.sh          # once: creates .env with the passwords, and puts the administrator's password in user secrets
./start.sh         # SQL Server, db-init (creates the database punchcard), Liquibase migrate, seed
./start.sh migrate # after you changed or added a function, view, procedure or trigger
./start.sh seed    # the seed again (it skips what is there)
./start.sh reset   # deletes the database volume; then ./start.sh builds everything again
```

On Windows without bash, `./init.ps1` and `./start.ps1` take the same commands. Compose reads `.env` by itself, so plain
`docker compose ...` commands (`docker compose ps`, `docker compose down -v`) work as well.

**Aspire** (`./start.sh aspire`) starts SQL Server, the migrations, the seed and the API in one dashboard and needs no
`.env`: Aspire makes its own passwords and shows the connection string in the dashboard.

The seed (`--seed` of the API, the `seed` service of compose) creates the `administrator` account and then the demo
scenario `software-house` (`src/Punchcard.Api/Seed/Scenarios/SoftwareHouse.cs`): 23 people with Polish names, projects,
assignments, four months of hours and months in every status.

### Where the passwords are

No password is written in this guide or anywhere in the repository's documentation.

| Who | Where the password is |
|---|---|
| `sa`, the SQL Server login | `MSSQL_SA_PASSWORD` in `.env` (created by `./init.sh`, git-ignored) |
| `administrator`, the first owner | `ADMIN_PASSWORD` in `.env`, also in the API's user secrets as `Seed:Passwords:administrator` |
| the people of the scenario | `Seed__ScenarioPassword` in `docker-compose.yml` (and in `src/Punchcard.Api/appsettings.Development.json`) |

The scenario's usernames are `name.surname` in ASCII, made by Bogus with a fixed seed: the same people every time. List
them with the query in [Who is who](#who-is-who).

## Connecting from VS Code

The tool this project uses is the **mssql** extension for VS Code (SQL Server). Microsoft documents it at
<https://learn.microsoft.com/en-us/sql/tools/visual-studio-code-extensions/mssql/mssql-extension-visual-studio-code>;
the labels below follow that documentation (November 2026). If a label in your version differs, the documentation is
right.

1. **Install it.** Open the **Extensions** view, search for `mssql`, install **SQL Server (mssql)** by Microsoft and
   reload when asked.
2. **Add a connection.** Open the **SQL Server** view in the side bar and select **Add Connection**, or run
   **MS SQL: Add Connection** from the Command Palette. Keep the input type **Parameters** and fill in:
   - server: `localhost,2443` (SQL Server writes a port after a comma, not a colon);
   - authentication type: **SQL Login**, user name `sa`, the password from `.env`; you may let the extension save
     it, it keeps passwords in VS Code's secure store, not in `settings.json`;
   - database: `punchcard` (type it if the list does not load);
   - the container's certificate is self-signed: in **Advanced**, under **Security**, trust the server certificate,
     otherwise the connection fails with a certificate error. The API does the same in its connection string
     (`TrustServerCertificate=True` in `docker-compose.yml`).

   **Test connection**, then **Connect**. The connection is saved in your VS Code settings (user or workspace).
3. **Browse.** The connection opens in **Object Explorer**: Databases → `punchcard` → Tables, Views, Programmability
   (stored procedures, functions). Every object of the application is in schema `app`, the logs in `audit`. Double-click
   a table, or **Edit Table Data**, to see its rows. Do not edit rows here: every change goes through a procedure, and a
   row written by hand has no `changed_by` and no audit.
4. **Run a query.** Create a file such as `scratch.sql` outside the repository (or anywhere git ignores), write the
   query, and run **MS SQL: Execute Query** (`Ctrl+Shift+E`). If the editor is not connected yet, it asks which
   connection to use; **MS SQL: Change Connection** switches it later. **MS SQL: Execute Selection or Current Statement**
   runs only the selected part. Results and messages (including a `THROW`) appear below the editor.

Other tools work as well: SSMS on Windows, the web client `dbx` that compose starts on <http://localhost:4224> (server
`mssql`, port 1433 from inside compose), or `sqlcmd` inside the container: `./connect-db.sh`.

## Queries you will run every day

These queries are not files of the repository; they were run on a database seeded with the scenario.

### What is in `app`

```sql
SELECT s.name AS [schema], o.name, o.type_desc
FROM sys.objects AS o
JOIN sys.schemas AS s ON s.schema_id = o.schema_id
WHERE s.name IN (N'app', N'audit') AND o.type IN ('U', 'V', 'P', 'IF', 'TF', 'FN', 'TR')
ORDER BY s.name, o.type_desc, o.name;
```

### Who is who

```sql
SELECT a.username, a.status, STRING_AGG(r.role, ', ') AS roles, e.name AS employee, s.name AS supervisor
FROM app.account_list AS a
LEFT JOIN app.account_roles AS r ON r.account_id = a.id
LEFT JOIN app.accounts AS x ON x.id = a.id
LEFT JOIN app.employees AS e ON e.id = x.employee_id
LEFT JOIN app.employees AS s ON s.id = e.supervisor_id
GROUP BY a.username, a.status, e.name, s.name
ORDER BY roles DESC, a.username;
```

### The last changes and the last calls

```sql
-- The last 20 changes of any audited table: whole rows before and after.
SELECT TOP (20) l.changed_at, l.table_name, l.row_id, l.action, a.username AS changed_by, l.acted_by, l.old_row, l.new_row
FROM audit.change_log AS l
LEFT JOIN app.accounts AS a ON a.id = l.changed_by
ORDER BY l.id DESC;

-- The last 20 procedure calls through the API, refused ones too.
SELECT TOP (20) c.called_at, a.username, c.procedure_name, c.result, c.error_number, c.problems, c.duration_ms, c.parameters
FROM audit.call_log AS c
LEFT JOIN app.accounts AS a ON a.id = c.user_id
ORDER BY c.id DESC;
```

### Calling a procedure by hand

A procedure wants the person who acts as `@user_id` and gives back `@problems`. In a transaction that you roll back, you
can try a call without changing anything:

```sql
DECLARE @me bigint = (SELECT id FROM app.accounts WHERE username = N'administrator');
DECLARE @changed bit, @problems nvarchar(max);

BEGIN TRANSACTION;
EXEC app.project_rename
    @user_id = @me, @code = 'PRJ-01', @name = N'   ',
    @changed = @changed OUTPUT, @problems = @problems OUTPUT;
SELECT @changed AS changed, @problems AS problems;
ROLLBACK;
```

An empty name is invalid data, so the result is `changed` NULL and
`[{"number":51021,"pointer":"#\/name","detail":"A name has 1 to 100 characters."}]` (`FOR JSON` writes `\/` for
`/`; a JSON reader turns it back). Give a real name such as `N'Mobile app'` and `changed` is 1; the `ROLLBACK` takes it
back. Keep the real name and change `@code` to a project that does not exist, such as `'NOPE-1'`, and the call stops
with `Msg 51401 ... The project does not exist.` in the messages instead: a `THROW`. The name is checked first, so with
an empty name you would still see 51021.

Note what you skipped by calling it this way: the API's checks before the call, and `audit.call_log`, which only
`DbSession` writes. The audit trigger still fires inside your transaction.

---
Previous: [1. Why the logic lives in the database](01-why-the-database.md) · [Contents](README.md) · Next: [3. Layout and Liquibase](03-layout-and-liquibase.md)
