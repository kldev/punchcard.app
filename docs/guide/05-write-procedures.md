# 5. Write procedures

Every change of data is a stored procedure in schema `app`. This chapter is the long one: the contract every procedure
keeps, and the patterns for the things that are easy to get wrong. The step list is
[the write recipe](../dev/write-operation.md); the model to copy is
`db/changelog/02-accounts/app.account_role_add.procedure.sql`.

## The contract

The shape every procedure has (a skeleton, not a file of the repository):

```sql
CREATE OR ALTER PROCEDURE app.<name>
    @user_id bigint,                          -- first: who acts
    ...the data...,
    ...outputs (@changed bit = NULL OUTPUT)...,
    @problems nvarchar(max) = NULL OUTPUT     -- last: what was wrong with the data
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;
    ...
    SET @problems = NULL;
END;
```

- **`@user_id` first.** The signed-in person, never a parameter of the request: `DbSession` adds it from the session
  ([chapter 1](01-why-the-database.md)). It is what the procedure writes into `changed_by` and what it checks rights
  against. NULL is a programming error (50001), not a refusal.
- **`SET NOCOUNT ON`** stops the "n rows affected" messages, which the client does not read.
- **`SET XACT_ABORT ON`**: any error, including a `THROW`, rolls back the **whole** transaction, the API's included. A
  half-written change cannot stay behind a refusal.
- **`@problems` last**, `NULL` on success: `DbSession` reads it after every call.
- **Outputs** say what happened (`@changed`, `@removed`, the new `@id`, a new `@row_version`); the record of the
  procedure reads them in `Result`.
- **A comment above** says the rule (with its place in `docs/domain.md`), what a repeat does, and every number it can
  refuse with, in the order it checks them.

## `@problems` or `THROW`

A procedure refuses in one of two ways, and the number tells the client which kind of refusal it is. The ranges, from
[db/errors.md](../../db/errors.md) and `src/Punchcard.Api/Errors/RefusedException.cs`:

| Numbers | Meaning | HTTP | How the procedure gives it |
|---|---|---|---|
| 50000–50999 | a programming error (no user, an audit routine called wrongly) | 500 | `THROW` |
| 51000–51299 | invalid data | 400 | `@problems`, every problem at once, then `RETURN` |
| 51300–51399 | not allowed | 403 | `THROW` |
| 51400–51499 | not found | 404 | `THROW` |
| 51900–51999 | a conflict with the stored data | 409 | `THROW` |

- **Invalid data** is something the person can correct in the form. Give them **every** problem at once, each with a
  `pointer` to its field (`#/name`, `#/cells/3/hours`), so the page can mark all fields in one round.
- **Everything else** stops at the first reason: there is nothing to fix in the form. `THROW` under `XACT_ABORT` ends
  the call and the transaction.
- A number that is not in `db/errors.md` does not exist. Take a free one in the right range and add its row there
  ([chapter 8](08-exercise-from-scratch.md) does it).

`@problems` is built with `FOR JSON PATH`, and the column names are the JSON keys:

```sql
SET @problems = (SELECT 51021 AS number, '#/name' AS pointer,
                        N'A name has 1 to 100 characters.' AS detail FOR JSON PATH);
RETURN;
```

Usually the data comes first (`@problems`), then the other refusals, each a `THROW`. Their order depends on the rule:
`app.account_role_remove` refuses changing one's own roles (51303) before it looks for the account (51405). What
matters is that the comment above the procedure lists the order the code follows, and the tests check it.

## Example: `app.project_rename`, line by line

`db/changelog/04-projects/app.project_rename.procedure.sql`, the whole file without its header:

```sql
-- A new name of a project (51021). The same name again changes nothing (@changed = 0). Refused: a project that does not
-- exist (51401), a closed project (51912: closed is final, so reports of past periods stay as they were).
CREATE OR ALTER PROCEDURE app.project_rename
    @user_id bigint,
    @code varchar(20),
    @name nvarchar(100),
    @changed bit = NULL OUTPUT,
    @problems nvarchar(max) = NULL OUTPUT
AS
BEGIN
    SET NOCOUNT, XACT_ABORT ON;

    IF @user_id IS NULL
        THROW 50001, N'The user is not set.', 1;

    SET @name = TRIM(@name);
    IF LEN(ISNULL(@name, N'')) = 0
    BEGIN
        SET @problems = (SELECT 51021 AS number, '#/name' AS pointer,
                                N'A name has 1 to 100 characters.' AS detail FOR JSON PATH);
        RETURN;
    END;

    DECLARE @status varchar(20) = (SELECT status FROM app.projects WITH (UPDLOCK, HOLDLOCK) WHERE code = @code);
    IF @status IS NULL
        THROW 51401, N'The project does not exist.', 1;
    IF @status = 'closed'
        THROW 51912, N'A closed project does not change.', 1;

    -- A binary comparison: a change of letter case only is a change too.
    UPDATE app.projects
    SET name = @name, changed_by = @user_id, changed_at = SYSUTCDATETIME()
    WHERE code = @code AND name <> @name COLLATE Latin1_General_BIN;

    SET @changed = CAST(@@ROWCOUNT AS bit);
    SET @problems = NULL;
END;
```

- The comment lists every number in order: 51021 (data), 51401 (not found), 51912 (conflict).
- `@name nvarchar(100)`: the length is in the parameter. A longer name would be cut by the parameter before the
  procedure sees it, so the API refuses it first (`[MaxLength(ProjectColumns.Name)]` on the request); the procedure
  can only see what fits.
- `SET @name = TRIM(@name)`: normalise before checking and before writing, so `"  App "` and `"App"` are the same name.
- The invalid name sets `@problems` and returns: 400.
- `WITH (UPDLOCK, HOLDLOCK)` on the read of the status: the row stays locked until the transaction ends, so nobody
  closes the project between this check and the update (see [Locks](#locks-a-check-two-calls-could-pass-at-once)).
- 51401 and 51912 are `THROW`s: 404 and 409.
- `changed_by = @user_id, changed_at = SYSUTCDATETIME()`: on every update.
- `name <> @name COLLATE Latin1_General_BIN`: the same name again updates nothing, so the audit gets no empty entry and
  `@changed` is 0. The comparison is binary because the default collation would call `app` and `App` equal.
- `@changed = CAST(@@ROWCOUNT AS bit)`: right after the `UPDATE`, before any other statement resets `@@ROWCOUNT`.

## A repeat changes nothing

A client that did not get the answer (a timeout, a double click) sends the same request again. The second call must not
fail and must not write a second change. So:

- an update compares old and new values in its `WHERE` and returns a bit (`@changed`); see `project_rename` above;
- an add of something that is there returns `@added = 0`, a remove of something that is not there `@removed = 0`, as
  `app.account_role_add` / `app.account_role_remove`;
- several columns at once compare with `EXCEPT`, which treats two NULLs as equal, as in
  `db/changelog/05-assignments/app.assignment_dates_change.procedure.sql`:

  ```sql
  UPDATE app.assignments
  SET starts_on = @starts_on, ends_on = @ends_on, changed_by = @user_id, changed_at = SYSUTCDATETIME()
  WHERE id = @assignment_id
    AND EXISTS (SELECT starts_on, ends_on EXCEPT SELECT @starts_on, @ends_on);

  SET @changed = CAST(@@ROWCOUNT AS bit);
  ```

## Locks: a check two calls could pass at once

A check that reads other rows ("is there another active owner?", "has this assignment any hours?") is only true while
nobody changes those rows. Two requests can run at the same moment; under the default isolation both read, both see
"fine", both write, and the rule is broken. The answer is to lock what the check reads:

- **`UPDLOCK`** takes an update lock on the rows read: a second caller who wants the same lock waits.
- **`HOLDLOCK`** keeps the locks (and the range, so no new row slips in) until the end of the transaction, not only
  until the end of the statement.

The model is the last owner in `db/changelog/02-accounts/app.account_role_remove.procedure.sql`:

```sql
-- The owner rows stay locked to the end of the transaction: two owners taking the role from each other at once
-- cannot both pass this check.
IF @role = 'owner'
   AND EXISTS (SELECT 1 FROM app.account_roles WHERE account_id = @account_id AND role = 'owner')
   AND NOT EXISTS (
       SELECT 1
       FROM app.account_roles AS r WITH (UPDLOCK, HOLDLOCK)
       JOIN app.accounts AS a ON a.id = r.account_id
       WHERE r.role = 'owner' AND r.account_id <> @account_id AND a.status = 'active'
   )
    THROW 51905, N'At least one active owner always remains.', 1;
```

Without the hints, owners A and B could take the role from each other at the same time: each sees the other as the
remaining owner, and nobody is left. With them, the second call waits for the first to commit and then sees the truth.

Procedures that lock the same tables lock them in the same order (the assignment procedures: the assignment, the
employee, the project, then the rows of hours), so that two of them never wait for each other forever. When a procedure only needs the lock and not the value, it counts into a variable that it never
reads, as `app.assignment_dates_change` and `app.hours_week_save` do (`DECLARE @locked int = (SELECT COUNT(*) ... WITH
(UPDLOCK, HOLDLOCK) ...)`).

## Before a `DELETE`: write who deletes

The audit trigger records a deleted row as it was, and takes `changed_by` from that row
([chapter 7](07-audit-and-call-log.md)). Delete straight away, and the audit says the row was deleted by whoever changed
it last. So a procedure first updates `changed_by`, then deletes, as
`db/changelog/05-assignments/app.assignment_delete.procedure.sql`:

```sql
-- The audit of a deleted row takes changed_by from that row: first write who deletes it.
UPDATE app.assignments SET changed_by = @user_id, changed_at = SYSUTCDATETIME() WHERE id = @assignment_id;
DELETE app.assignments WHERE id = @assignment_id;
SET @problems = NULL;
```

The update writes its own audit entry; that is fine, the delete that follows carries the right person.

## The row version: what the person saw

Some data is edited on a page that was read a while ago: a week of hours, a month that is sent or approved. If somebody
else changed it in the meantime, saving the page would overwrite their change without anyone knowing. So such tables
have a column `row_version rowversion`: SQL Server changes it on every update of the row. The page reads it, sends it
back with the change, and the procedure compares:

`db/changelog/07-months/app.month_act.procedure.sql`:

```sql
SELECT @month_id = id, @status = status, @version = row_version
FROM app.months WITH (UPDLOCK, HOLDLOCK)
WHERE employee_id = @employee_id AND month = @month;
...
IF ISNULL(@version, 0x) <> ISNULL(@row_version, 0x)
    THROW 51902, N'The month changed since you read it.', 1;
```

and gives the new version back as an output, so the page can go on without reading again:

```sql
SET @row_version = (SELECT row_version FROM app.months WHERE id = @month_id);
```

A conflict is 409: the person reloads and decides again. `ISNULL(..., 0x)` handles a month without a row yet, whose
version the page sends as null.

## JSON input: many rows in one call

A week of hours is up to 200 cells, saved together or not at all. A procedure takes them as one `nvarchar(max)` JSON
parameter and reads it with `OPENJSON` into a table variable, as
`db/changelog/06-hours/app.hours_week_save.procedure.sql`:

```sql
INSERT @c (idx, project_code, day, minutes, note, row_version)
SELECT CAST(j.[key] AS int), UPPER(TRIM(c.project_code)), c.day, c.minutes, NULLIF(TRIM(c.note), N''), c.row_version
FROM OPENJSON(ISNULL(@cells, N'[]')) AS j
CROSS APPLY OPENJSON(j.value) WITH (
    project_code varchar(max)   '$.projectCode', -- not cut: a too long code finds no project
    day          date           '$.day',
    minutes      int            '$.minutes',
    note         nvarchar(max)  '$.note',
    row_version  varbinary(8)   '$.rowVersion'   -- base64 in JSON
) AS c;
```

- The outer `OPENJSON` without `WITH` gives `[key]`, the index of each element: the procedure uses it in pointers
  (`#/cells/3/hours`), so the page knows which cell is wrong.
- The columns are wide (`varchar(max)`, `nvarchar(max)`) on purpose: a value that is too long must reach the check and
  be refused, not be cut silently.
- `varbinary(8)` reads the base64 string of JSON as bytes, which is how a `rowversion` travels to the page and back.

Then every check is one `SELECT` over the table variable, and the problems come in rounds, each round with all of its
own: first the request itself, then the stored data, then the conflicts. One round is a `UNION ALL` of checks:

```sql
SELECT idx, 51001, CONCAT('#/cells/', idx, '/hours'), N'Hours are from 0 to 24, in steps of 15 minutes.'
FROM @c WHERE minutes IS NULL OR minutes < 0 OR minutes > 1440 OR minutes % 15 <> 0
UNION ALL
SELECT idx, 51003, CONCAT('#/cells/', idx, '/note'), N'A note has at most 500 characters.'
FROM @c WHERE LEN(note) > 500
```

This procedure also returns its conflicts (51901, 51906) in `@problems` rather than with `THROW`, because a conflict
belongs to one cell and the page needs its pointer. The status of the answer comes from the first problem's number:
409 when the first one is a conflict.

## A shared problems function

When two procedures check the same rules (creating an assignment and changing its dates), the rules are written once,
as an inline table function that returns problems as rows. `db/changelog/05-assignments/app.assignment_problems.function.sql`:

```sql
CREATE OR ALTER FUNCTION app.assignment_problems(
    @assignment_id bigint,
    @employee_id bigint,
    @project_id bigint,
    @starts_on date,
    @ends_on date
)
RETURNS TABLE
AS
RETURN
    SELECT 51022 AS number, '#/from' AS pointer, N'An assignment has a first day.' AS detail
    WHERE @starts_on IS NULL
    UNION ALL
    SELECT 51022, '#/to', N'The end of an assignment is not before its start.'
    WHERE @ends_on < @starts_on
    UNION ALL
    SELECT 51024, '#/from', CONCAT(N'The assignment starts before the project (', p.starts_on, N').')
    FROM app.projects AS p WHERE p.id = @project_id AND @starts_on < p.starts_on
    ...
```

Each check is a `SELECT` that returns a row only when something is wrong. Both procedures lock the rows, then turn the
function's rows into `@problems`, as `db/changelog/05-assignments/app.assignment_create.procedure.sql`:

```sql
SET @problems = (
    SELECT number, pointer, detail
    FROM app.assignment_problems(NULL, @employee_id, @project_id, @starts_on, @ends_on)
    FOR JSON PATH
);
IF @problems IS NOT NULL
    RETURN;
```

An inline function (`RETURNS TABLE AS RETURN SELECT ...`) is expanded into the calling query like a view, so it costs
nothing extra. It reads but does not lock: the caller locks first, as the function's comment says.

## Today

Rules about dates ask `app.company_today()`, never `GETDATE()` or `SYSUTCDATETIME()`:
`db/changelog/00-core/app.company_today.function.sql` gives today's date in Poland, with summer time. At 00:30 in
Warsaw, the UTC date is still yesterday, and an employment that ended yesterday must already be over.

```sql
DECLARE @today date = (SELECT today FROM app.company_today());
```

Moments (`changed_at`, `created_at`) stay in UTC: `SYSUTCDATETIME()`.

---
Previous: [4. Tables](04-tables.md) · [Contents](README.md) · Next: [6. Reads](06-reads.md)
