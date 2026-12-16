# 4. Tables

A table holds the data and the rules that never depend on who writes: types, keys, `CHECK`s. Rules that depend on other
rows, on the person or on today are in the procedures ([chapter 5](05-write-procedures.md)).

## The conventions

- **`id bigint IDENTITY`** as the primary key of every table, even when a natural key exists (a project's code, a
  person's month). Other tables point at `id`; the natural key gets a unique constraint. The audit needs `id` to know
  which row changed.
- **`changed_by bigint NULL`** and **`changed_at datetime2(3)`** with a default of `SYSUTCDATETIME()`: who wrote the row
  last, and when, in UTC. Every procedure writes both; the audit reads `changed_by` from the row
  ([chapter 7](07-audit-and-call-log.md)).
- **Named constraints**: `pk_<table>`, `fk_<table>_<what it points at>` (`fk_assignments_employee`), `ck_<table>_<what>`, `ux_<table>_<columns>`,
  `df_<table>_<column>`. A named constraint gives a readable error and can be dropped by name later.
- **Codes are `varchar` with a `CHECK`**, not lookup tables: `status varchar(20) CHECK (status IN (...))`. The list of
  codes is short, fixed by the domain, and the API has the same list (`Common/` constants).
- **Minutes, not hours.** Hours are kept as whole minutes in steps of 15 (`int` with `CHECK (x % 15 = 0)`). There is no
  rounding in a sum of integers; the API turns minutes into hours for the client.
- **Dates as `date`**, a day without time, in the company's time zone (`app.company_today`). Moments as
  `datetime2(3)` in UTC.
- **A comment above the table**: what a row means, which rule of `docs/domain.md` it serves, what is never deleted, and
  whether it is audited.
- **Audited by default.** `db/scripts/new-sql.sh <module> audit <table>` writes its audit trigger. Logs (the tables of
  `audit`) are not audited.

`new-sql.sh <module> table <name>` writes the frame with `id`, `changed_by` and `changed_at` already in it.

## Example: `app.projects`

`db/changelog/04-projects/01-app.projects.table.sql`:

```sql
-- Something hours are recorded on (docs/domain.md, Project). The code, such as PRJ-07, is what people type and see; it
-- never changes, and id is for the audit and the keys of other tables. Planned hours are kept as whole minutes in steps
-- of 15, as every number of hours. Nothing is deleted: a project ends as closed. Audited (app.tr_projects_audit).
CREATE TABLE app.projects
(
    id              bigint IDENTITY NOT NULL CONSTRAINT pk_projects PRIMARY KEY,
    code            varchar(20)     NOT NULL CONSTRAINT ux_projects_code UNIQUE,
    name            nvarchar(100)   NOT NULL CONSTRAINT ck_projects_name CHECK (LEN(name) >= 1),
    status          varchar(20)     NOT NULL CONSTRAINT df_projects_status DEFAULT 'planned'
        CONSTRAINT ck_projects_status CHECK (status IN ('planned', 'active', 'on_hold', 'closed')),
    starts_on       date            NOT NULL,
    ends_on         date            NULL,
    planned_minutes int             NULL
        CONSTRAINT ck_projects_planned_minutes CHECK (planned_minutes > 0 AND planned_minutes % 15 = 0),
    changed_by      bigint          NULL,
    changed_at      datetime2(3)    NOT NULL CONSTRAINT df_projects_changed_at DEFAULT SYSUTCDATETIME(),
    CONSTRAINT ck_projects_dates CHECK (ends_on IS NULL OR ends_on >= starts_on),
    -- 2 to 20 upper-case letters, digits or dashes, starting with a letter (51020). The dashes go first: a dash inside
    -- [] would be read as a range.
    CONSTRAINT ck_projects_code CHECK (
        LEN(code) >= 2
        AND code COLLATE Latin1_General_BIN LIKE '[A-Z]%'
        AND REPLACE(code, '-', '') COLLATE Latin1_General_BIN NOT LIKE '%[^A-Z0-9]%'
    )
);
```

Line by line, what is not obvious:

- `code varchar(20) ... ux_projects_code UNIQUE`: the natural key. `varchar`, not `nvarchar`: a code is ASCII by its
  rule. Other tables still point at `id`.
- `name nvarchar(100) ... CHECK (LEN(name) >= 1)`: names are Unicode (Polish letters). `LEN` ignores trailing spaces,
  so a name of spaces only is refused too; the procedure trims it before writing.
- `status ... DEFAULT 'planned' ... CHECK (status IN (...))`: a code with its list. The flow between statuses (which
  change is allowed) is not a table rule, it is in `app.project_status_change`.
- `planned_minutes int NULL ... CHECK (planned_minutes > 0 AND planned_minutes % 15 = 0)`: hours as minutes in steps of
  15; NULL means "not planned". A `CHECK` lets NULL through, so there is no `OR planned_minutes IS NULL`.
- `ck_projects_dates`: a rule between two columns of one row is a table constraint.
- `ck_projects_code`, the interesting one:
  - `COLLATE Latin1_General_BIN`: the database's default collation ignores case, so `[A-Z]` would match `a` as well. A
    binary collation compares the code points, and `[A-Z]` means only upper-case letters.
  - `REPLACE(code, '-', '') ... NOT LIKE '%[^A-Z0-9]%'`: "nothing but letters and digits once the dashes are gone".
    Removing the dashes first avoids putting `-` inside `[]`, where `A-Z` already shows that a dash means a range.
  - The comment names the error number (51020) the API and the procedure give for the same rule.

The constraints are the last line of defence. A procedure checks the same rules first and gives a clear problem with a
number ([chapter 5](05-write-procedures.md)); a constraint that fires means a procedure missed a check, and the client
gets 500.

---
Previous: [3. Layout and Liquibase](03-layout-and-liquibase.md) · [Contents](README.md) · Next: [5. Write procedures](05-write-procedures.md)
