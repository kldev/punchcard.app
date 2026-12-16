# 6. Reads

A read never goes to a table. It goes to a **view** or an **inline table function** in schema `app`, and the API reads
those with EF Core. The step list is [the read recipe](../dev/read-operation.md); the model to copy is
`app.sign_in_history` → `SignInHistoryRow` → `ListSignIns.cs`.

## Why a view between the API and the tables

- **Only what a reader may see.** A view chooses its columns: `app.account_list` has no `password_hash`, and nothing
  that reads accounts can show one by mistake.
- **`audit` stays closed.** The API reads the audit tables only through views in `app`, which decide which rows and
  columns leave the log.
- **Rules of reading in one place.** A computed value that several screens show is computed once, in the view. For
  example `app.account_list` says `blocked` for an account whose employment has ended, as the sign-in sees it.
- **The tables can change** without the API noticing, as long as the view keeps its columns.

A read that needs parameters (a period, a person) is an **inline table function**, which the database expands into the
query like a view, so filters on its result still use indexes.

## The view: `app.sign_in_history`

`db/changelog/03-auth/app.sign_in_history.view.sql`:

```sql
--changeset developer:app.sign_in_history runOnChange:true splitStatements:false
--comment: the sign-in attempts of accounts for reading; attempts with an unknown username have no account and are not here

CREATE OR ALTER VIEW app.sign_in_history
AS
SELECT
    l.id,
    l.account_id,
    l.attempted_at,
    l.result,
    l.session_id,
    l.locked_until,
    l.ip_address,
    l.user_agent
FROM audit.sign_in_log AS l
WHERE l.account_id IS NOT NULL;
```

The log in `audit.sign_in_log` also has attempts with a username that does not exist. The view leaves them out: they
belong to nobody, and showing them on an account's page would be wrong. Every column is named; `SELECT *` would let a new
column of the log through without anyone deciding to.

## The row: `SignInHistoryRow`

One class per view, in `src/Punchcard.Api/Persistence/Read/`, with `[Column]` on every property: C# names stay C#, the
database names stay snake_case.

`src/Punchcard.Api/Persistence/Read/SignInHistoryRow.cs`:

```csharp
/// <summary>A row of the view sign_in_history: one sign-in attempt of an account.</summary>
public sealed class SignInHistoryRow
{
    [Column("id")]
    public long Id { get; init; }

    [Column("account_id")]
    public long AccountId { get; init; }

    [Column("attempted_at")]
    public DateTime AttemptedAt { get; init; }

    [Column("result")]
    public required string Result { get; init; }
    ...
}
```

Nullable columns are nullable properties (`long? SessionId`). `DateTime` columns are read as UTC.

## The mapping: `ReadDbContext`

`src/Punchcard.Api/Persistence/Read/ReadDbContext.cs` maps only views and functions. It has no tables, no migrations
(Liquibase owns the schema), no tracking, and `SaveChanges` throws: writes go through procedures.

```csharp
public IQueryable<SignInHistoryRow> SignInHistory => Set<SignInHistoryRow>();
...
modelBuilder.Entity<SignInHistoryRow>(e =>
{
    e.HasNoKey();
    e.ToView("sign_in_history", "app");
});
```

A table function is a method that EF translates into a call of the function, as the reports' `app.report_entries`:

```csharp
/// <summary>app.report_entries(@from, @to): the hours entries of a period, for the reports.</summary>
public IQueryable<ReportEntryRow> ReportEntries(DateOnly from, DateOnly to) =>
    FromExpression(() => ReportEntries(from, to));
...
modelBuilder
    .HasDbFunction(typeof(ReadDbContext).GetMethod(nameof(ReportEntries))!)
    .HasName("report_entries")
    .HasSchema("app");
```

## The slice: `ListSignIns`

`src/Punchcard.Api/Features/Accounts/ListSignIns.cs` reads the view with LINQ. The query string is validated before
the handler runs; the handler builds the query, orders it and cuts one slice:

```csharp
var attempts = db.SignInHistory.Where(s => s.AccountId == query.AccountId);
if (query.Results.Count > 0)
    attempts = attempts.Where(s => query.Results.Contains(s.Result));

// id breaks ties of the same millisecond: a stable order, so no row moves between slices.
return await attempts
    .OrderByDescending(s => s.AttemptedAt)
    .ThenByDescending(s => s.Id)
    .Select(s => new Response(
        s.AttemptedAt,
        s.Result,
        s.SessionId,
        s.LockedUntil,
        s.IpAddress,
        s.UserAgent
    ))
    .ToSliceAsync(query.Page, query.PageSize, ct);
```

- The `Where`, `OrderBy` and `Select` become one SQL query over the view; nothing is filtered in memory.
- **A stable order**: the last `ThenBy` is a unique column, or two rows of the same time could swap places between two
  pages.
- **`ToSliceAsync`** (`src/Punchcard.Api/Common/SliceResponse.cs`) reads one row more than the page size to know whether
  there is a next page. The answer is `SliceResponse<T>(Content, HasMore)`, without a total: counting a filtered list
  would cost a second query, and the screen only needs "more".
- A missing parent (the account) is a refusal like in a procedure, 404 with 51405:
  `throw new RefusedException([new Problem(51405, null, "The account does not exist.")])`.
- Queries run without a transaction; `TransactionBehavior` opens one only for commands.

## What to check in a new view

- Is every column one that every reader of it may see? If only some readers may, the slice filters by the person
  (for example by supervisor), and the view gives the column the filter needs (`supervisor_id`).
- Does it read `audit` directly from the API anywhere? It should not: add a view.
- Is a sum stored anywhere? It should not be: views and functions add rows up when asked (`app.report_entries` returns
  entries, and the reports sum them).

---
Previous: [5. Write procedures](05-write-procedures.md) · [Contents](README.md) · Next: [7. Audit and the call log](07-audit-and-call-log.md)
