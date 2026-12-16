# Recipe: changing the database

The changelog is one folder per module, `db/changelog/<nn>-<module>/`: `00-core` (schemas, audit, the company's
calendar), `01-employees`, `02-accounts`, `03-auth` (sessions and sign-in), `04-projects`, `05-assignments`, `06-hours`, `07-months`, `08-reports` (reads only).
A module matches an area of the API (`src/Punchcard.Api/Features/<Area>`). Every object is in one file, named by what
it is:

| File | What | Runs |
|---|---|---|
| `<nn>-<schema>.<table>.table.sql` | a table with its keys, constraints and indexes | once |
| `<schema>.<name>.function.sql` | an inline table function | again on every change (`runOnChange`) |
| `<schema>.<name>.view.sql` | a view | again on every change |
| `<schema>.<name>.procedure.sql` | a procedure | again on every change |
| `<schema>.<name>.trigger.sql` | a trigger, such as `app.tr_<table>_audit` | again on every change |
| `<nn>-<name>.data.sql` | data; `context:dev` for local development only | once |

`db/changelog.yaml` reads them in phases, each over every module in path order: all tables, then functions, views,
procedures, triggers and data. So a view may read a table of a later module and a procedure may call a function of
any module. Within a module `<nn>` orders the tables (a foreign key needs its table first) and the data.

## A new file

`db/scripts/new-sql.sh [module] [table|function|view|procedure|audit|data] [name] [comment] [--dev]` writes the file
with its header; every argument left out is asked for. With `pwsh`: `db/powershell/New-Sql.ps1`, the same file byte for
byte (LF, UTF-8 without BOM). Never name a file by hand.

- `module`: an existing one (`projects` or `04-projects`) or a new one, which gets the next number.
- `name`: snake_case; `audit.<name>` for schema `audit`, `app` otherwise. For `audit` it is the table, and the file is its
  audit trigger. For data it is a few words.
- The changeset id is the file name without the kind: `app.project_create`, `01-app.projects`.

## Changing an object

- A function, view, procedure or trigger: edit its file. The changeset runs again; `CREATE OR ALTER` replaces the object.
- A table: **until there is production, edit its file in place** (the whole shape of a table is in one file), then
  recreate the databases: `./start.sh reset` (or `./start.ps1 reset`), `./start.sh aspire-reset`. Say so in the change.
  Liquibase refuses a database built from the old file (the checksum differs), so a forgotten reset shows at once. After
  production, a change of a table will be a new numbered file in its module.
- Data that ran is not edited either: a new data file, or the same rule as tables while there is no production.
- One statement batch per file (`splitStatements:false`, no `GO`: it is not T-SQL). `CREATE SCHEMA` and similar go
  through `EXEC (N'...')`.

## A new table

- `id bigint IDENTITY` primary key, `changed_by bigint NULL`, `changed_at datetime2(3) DEFAULT SYSUTCDATETIME()` (the
  script writes them); named constraints (`pk_`, `fk_`, `ck_`, `ux_`, `df_`); codes as `varchar` with a `CHECK`.
- Audited by default: `db/scripts/new-sql.sh <module> audit <table>` writes `app.tr_<table>_audit.trigger.sql`, which
  calls `audit.audit_trigger_create`. It records whole rows in `audit.change_log`.
- Columns that change on their own (counters, last-used times) make noise in the audit: the table then gets its own
  trigger that skips them, as `02-accounts/app.tr_accounts_audit.trigger.sql`. Never call `audit_trigger_create` for
  such a table: it would replace the trigger.
- Logs (`audit.call_log`, `audit.sign_in_log`) have no audit trigger.

## After a change

- Local compose database: `./start.sh migrate` (a changed table: `./start.sh reset`). Aspire applies the changelog on
  every `./start.sh aspire`.
- Tests build a fresh database from the changelog on every run: a broken file fails them all at the start, with
  Liquibase's output in the error.
