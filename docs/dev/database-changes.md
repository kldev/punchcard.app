# Recipe: changing the database

`db/changelog.yaml` runs every `.sql` under `db/changelog/` in path order: `2026/1-ddl`, `2026/2-data`, then `routines/`.

## Which file

| Change | Where |
|---|---|
| table, index, constraint, trigger, procedure | new file: `db/scripts/new-ddl.sh "<name>"` → `2026/1-ddl/<yyyymmdd>-<nn>-<name>.sql` |
| data (dictionaries, backfill) | new file: `db/scripts/new-data.sh "<name>" [--dev]` → `2026/2-data/` |
| view, table function | `routines/views|functions/<name>.sql`, `runOnChange`, edit in place |

- One changeset per file; its id is the file name. Never name the file by hand: the script numbers it.
- A changeset that ran is not edited: a change is a new file (`CREATE OR ALTER` for routines, `ALTER TABLE` for
  tables). This is not a production project, so editing in place is allowed when it keeps the history clean — then the
  databases must be recreated (`./start.sh reset`, `./start.sh aspire-reset`) and the change must say so.
- `CREATE SCHEMA` and `CREATE PROCEDURE` must be alone in a batch: wrap them in `EXEC (N'...')` or keep one per file
  with `splitStatements:false`. No `GO` (it is not T-SQL).

## A new table

- `id bigint IDENTITY` primary key, `changed_by bigint NULL`, `changed_at datetime2(3) DEFAULT SYSUTCDATETIME()`;
  named constraints (`pk_`, `fk_`, `ck_`, `ux_`, `df_`); codes as `varchar` with a `CHECK`.
- Audited by default: a second changeset `EXEC audit.audit_trigger_create @schema = N'app', @table = N'<table>';`
  (model: `20261212-18-audit-account-roles-changes.sql`). It records whole rows in `audit.change_log`.
- Columns that change on their own (counters, last-used times) make noise in the audit: the table then gets its own
  trigger that skips them, as `app.accounts` in `20261212-21-accounts-audit-without-sign-in-noise.sql`. Do not call
  `audit_trigger_create` for such a table again: it would replace the trigger.
- Logs (`audit.call_log`, `audit.sign_in_log`) have no audit trigger.
- Backfill existing rows in the same changeset as the table (see the employee role in `20261212-17-account-roles-table.sql`).

## After a change

- Local compose database: `./start.sh migrate`. Aspire applies the changelog on every `./start.sh aspire`.
- Tests build a fresh database from the changelog on every run: a broken changeset fails them all at the start, with
  Liquibase's output in the error.
