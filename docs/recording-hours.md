# Saving hours, sending and deciding

What happens in the database of [Punchcard](../README.md) when somebody saves a week of hours, sends a month, or decides
about it. **Status: design.** The meaning of each thing is in [domain.md](domain.md).

## The hours table

People type **the total hours** on a project on a day. There is one row per person, project and day.

| Column | Meaning |
|---|---|
| employee, project, day | the key |
| minutes | more than 0 and at most 1 440, in steps of 15; a cleared cell has no row |
| note | optional |
| row version | `rowversion`; changes with every save of the row |
| created at, changed at, trace id | when the row was added and last changed, and the request that did it |

- Check constraints keep minutes in range and in steps of 15, so not even a bug can store 7:20 or zero.
- Weeks, projects and reports are views on this table. **No sum is stored.**
- Earlier numbers are not kept: an update overwrites the row. Projects and assignments are recorded by triggers as before;
  hours are not, by decision.

## Saving a week

The sheet sends only the cells that changed, each with the row version it saw, or none for an empty cell. The whole save succeeds or nothing is
written.

```mermaid
sequenceDiagram
    autonumber
    participant S as Hours sheet
    participant A as SaveWeek slice
    participant M as Mediator pipeline
    participant P as Procedure

    S->>A: week · changed cells with the row version each was based on
    A->>M: command with the person from the session
    M->>M: open a transaction that knows who acts
    M->>M: domain checks hours · days · duplicates
    alt problems
        M-->>S: 400 with all of them · each with its cell
    else correct
        M->>P: save the cells
        P->>P: lock the months of the week
        P->>P: compare row versions
        alt a cell changed elsewhere
            P-->>S: 409 with the current numbers of those cells
        else refused by a rule
            P-->>S: all reasons together · each with its cell
        else allowed
            P->>P: one MERGE · add · change · remove
            P-->>M: counts of added · changed · removed
            M->>M: commit
            M-->>S: 200 · the page reloads the week
        end
    end
```

### New cells and row versions

The page never makes up a row version. It only sends back what it got with the week:

| What the person did | What the page sends for the cell |
|---|---|
| typed into an **empty** cell | the minutes, `rowVersion: null` |
| changed a filled cell | the minutes, the `rowVersion` it got with the week |
| cleared a filled cell | `minutes: 0`, the `rowVersion` it got with the week |

The database makes the row version. An `INSERT` gives the new row its first one, every `UPDATE` a new one. The page gets
them by reloading the week after the save; until then **Save** waits, so the next save is never based on old versions.

**For a new cell, `null` is the version.** It means "I saw this cell empty". If somebody filled the same cell in the
meantime, the row exists and its version is not `null`, so the save is a conflict like any other:

| The page sent | The table has | Result |
|---|---|---|
| `null` | no row | new cell, inserted |
| `null` | a row | **conflict**: somebody filled it in the meantime |
| a version | the same version | changed or cleared |
| a version | another version | **conflict**: changed in the meantime |
| a version | no row | **conflict**: cleared in the meantime |

The JSON of a save, as the API passes it to the procedure:

```json
[
  { "projectCode": "PRJ-07", "day": "2026-10-09", "minutes": 360, "note": "left at 14:00", "rowVersion": "0x00000000000007D1" },
  { "projectCode": "PRJ-07", "day": "2026-10-10", "minutes": 120, "note": null, "rowVersion": null }
]
```

How the procedure reads it and finds conflicts, before the `MERGE`:

```sql
DECLARE @cells TABLE
(
    project_code varchar(20)   NOT NULL,
    day          date          NOT NULL,
    minutes      int           NOT NULL,
    note         nvarchar(500) NULL,
    row_version  binary(8)     NULL,
    PRIMARY KEY (project_code, day)
);

INSERT @cells (project_code, day, minutes, note, row_version)
SELECT j.project_code, j.day, j.minutes, j.note, CONVERT(binary(8), j.row_version, 1)
FROM OPENJSON(@cells_json)
WITH (
    project_code varchar(20)   '$.projectCode',
    day          date          '$.day',
    minutes      int           '$.minutes',
    note         nvarchar(500) '$.note',
    row_version  varchar(18)   '$.rowVersion'
) AS j;

INSERT @p (number, pointer, detail)
SELECT 51906, CONCAT('#/cells/', s.project_code, '/', s.day), N'This cell was changed elsewhere. Reload the week.'
FROM @cells AS s
LEFT JOIN app_data.hours AS t WITH (UPDLOCK, HOLDLOCK)
    ON t.employee_id = @user_id
   AND t.project_code = s.project_code
   AND t.day = s.day
WHERE s.row_version IS DISTINCT FROM t.row_version;
```

What it does: reads the JSON into a table variable, turning the hex text back into `binary(8)`; the primary key of the
table variable refuses a cell sent twice. Then it joins each cell with its row and reports every cell whose version differs
from what the page saw. `IS DISTINCT FROM` treats two NULLs as equal, so it covers all five cases of the table above in one
condition. `UPDLOCK, HOLDLOCK` keep the rows, and the empty cells, locked until the `MERGE`.

> **Po polsku:**
>
> - Front nigdy nie wymyśla wersji wiersza. Dla pustej komórki wysyła `rowVersion: null`, co znaczy „widziałem tę komórkę
>   pustą”. Dla wypełnionej odsyła wersję, którą dostał razem z tygodniem.
> - Wersję nadaje baza: `INSERT` daje pierwszą, każdy `UPDATE` następną. Front poznaje je, przeładowując tydzień po zapisie.
> - `OPENJSON(...) WITH (...)` – zamienia tablicę JSON na wiersze z podanymi kolumnami; `'$.projectCode'` to ścieżka pola
>   w obiekcie.
> - `CONVERT(binary(8), j.row_version, 1)` – tekst `0x00000000000007D1` z powrotem na 8 bajtów; styl 1 oznacza tekst
>   szesnastkowy z przedrostkiem `0x`. NULL zostaje NULL.
> - `PRIMARY KEY (project_code, day)` w zmiennej tabelowej – ta sama komórka podana dwa razy daje błąd od razu. W gotowej
>   procedurze duplikaty sprawdza się wcześniej i zgłasza jako problem, nie jako błąd.
> - `LEFT JOIN app_data.hours` – do każdej wysłanej komórki jej wiersz w tabeli, jeśli istnieje.
> - `s.row_version IS DISTINCT FROM t.row_version` – „wersje są różne”, przy czym NULL i NULL to to samo. Jeden warunek
>   obejmuje wszystkie przypadki z tabeli: nowa komórka, którą ktoś w międzyczasie wypełnił; zmieniona; wyczyszczona.
> - `WITH (UPDLOCK, HOLDLOCK)` – blokuje te wiersze, a także puste komórki, do końca transakcji, więc między sprawdzeniem
>   a `MERGE` nikt ich nie zmieni.

## Other new records

Not only cells are new. Whatever is new has no row version until the database gives it one:

| Record | The key | On create |
|---|---|---|
| project | the code, typed by a manager | the procedure refuses a taken code (51908) and returns `@row_version` |
| assignment, employee | `id` from `NEWSEQUENTIALID()` | the procedure returns `@id` and `@row_version` as outputs; the page uses them from then on |
| month | the person and the first day | created by the first save of hours in it; the page reads it with its row version |

The page never generates ids for the database. A create that is sent twice is caught by a unique key (the project code, the
same person, project and days of an assignment), never by an id the page made up.

> **Po polsku:** nowy rekord nie ma wersji, dopóki nie nada jej baza. Projekt ma kod wpisany przez managera; zajęty kod
> procedura odrzuca. Przypisanie i pracownik dostają `id` z bazy (`NEWSEQUENTIALID()`), a procedura zwraca `@id`
> i `@row_version` w parametrach wyjściowych. Miesiąc powstaje przy pierwszym zapisie godzin. Front nie wymyśla
> identyfikatorów; podwójne utworzenie zatrzymuje klucz unikalny.

### Procedure steps

1. Read the cells from JSON into a table variable with `OPENJSON`. **Look for duplicates first**: a cell twice in the source
   would make `MERGE` fail with error 8672, so it is refused as a problem of the request instead.
2. Lock the person's month rows that the week touches, with an update lock to the end of the transaction. Different people
   never wait for each other.
3. Join each cell with its row. A cell whose row version is not the one the page sent, or that exists although the page
   saw it empty, is a **conflict**: the answer lists those cells with their current numbers.
4. Check the rules for every changed cell and collect all problems. If there are any, stop before writing.
5. One `MERGE`, with `OUTPUT` into a table variable so the answer says what happened to each cell.
6. Return how many cells were added, changed and removed. The page reloads the week after the commit.

```sql
MERGE app_data.hours WITH (HOLDLOCK) AS t
USING @cells AS s
   ON t.employee_id = @user_id
  AND t.project_code = s.project_code
  AND t.day = s.day
WHEN MATCHED AND s.minutes = 0 THEN
    DELETE
WHEN MATCHED AND EXISTS (SELECT t.minutes, t.note EXCEPT SELECT s.minutes, s.note) THEN
    UPDATE SET minutes = s.minutes, note = s.note, changed_at = SYSUTCDATETIME(), changed_by = @user_id
WHEN NOT MATCHED BY TARGET AND s.minutes > 0 THEN
    INSERT (employee_id, project_code, day, minutes, note, changed_by)
    VALUES (@user_id, s.project_code, s.day, s.minutes, s.note, @user_id)
OUTPUT $action, COALESCE(inserted.project_code, deleted.project_code), COALESCE(inserted.day, deleted.day)
    INTO @changed_cells (action, project_code, day);
```

> **Po polsku:**
>
> - `MERGE app_data.hours WITH (HOLDLOCK) AS t` – cel to tabela godzin. `HOLDLOCK` blokuje przejrzany zakres do końca
>   transakcji.
> - `USING @cells AS s` – źródło to komórki z żądania, odczytane z JSON.
> - `ON ...` – jak dopasować komórkę do wiersza: osoba, projekt i dzień.
> - `WHEN MATCHED AND s.minutes = 0 THEN DELETE` – wiersz jest, a przyszło zero: usuń.
> - `WHEN MATCHED AND EXISTS (SELECT t.minutes, t.note EXCEPT SELECT s.minutes, s.note) THEN UPDATE` – wiersz jest i coś się
>   różni: zmień. `EXCEPT` zwraca wiersz, gdy wartości są różne, a dwa NULL traktuje jako równe; zwykłe `<>` z NULL daje
>   „nieznane” i nic by nie zmieniło.
> - `WHEN NOT MATCHED BY TARGET AND s.minutes > 0 THEN INSERT` – wiersza nie ma, a przyszło więcej niż zero: dodaj.
> - `OUTPUT $action, ...` – dla każdej zmienionej komórki zapisuje akcję (`INSERT`, `UPDATE`, `DELETE`) i klucz do zmiennej
>   tabelowej. `COALESCE(inserted..., deleted...)` bierze klucz z nowej wersji, a przy usunięciu ze starej.
> - Średnik na końcu jest wymagany przez `MERGE`.

The counts for the answer come from the same table variable:

```sql
SELECT @added   = COUNT(CASE WHEN action = 'INSERT' THEN 1 END),
       @changed = COUNT(CASE WHEN action = 'UPDATE' THEN 1 END),
       @removed = COUNT(CASE WHEN action = 'DELETE' THEN 1 END)
FROM @changed_cells;
```

> **Po polsku:**
>
> Liczy, ile komórek dodano, zmieniono i usunięto. `COUNT(CASE WHEN ... THEN 1 END)` liczy tylko wiersze, dla których `CASE`
> dało 1; dla pozostałych daje NULL, a `COUNT` pomija NULL.

| Case | Branch |
|---|---|
| a new number in an empty cell | `NOT MATCHED BY TARGET` → insert |
| a different number or note | `MATCHED` with a difference → update |
| zero in a filled cell | `MATCHED` with zero → delete |
| the same number again | `MATCHED` without a difference → nothing |
| zero in an empty cell | nothing |

- **No `NOT MATCHED BY SOURCE`.** The page sends only changed cells, so a cell missing from the request means "not
  touched", never "cleared". Clearing is an explicit zero.
- `HOLDLOCK` keeps two saves from both inserting the same new cell; together with the month lock it is belt and braces.
- `EXISTS (... EXCEPT ...)` compares with NULL notes correctly, where `<>` would not.
- `OUTPUT` goes into a table variable, because `OUTPUT INTO` cannot target a table with foreign keys or triggers.
- The statement ends with a semicolon, which `MERGE` requires.

### What the procedure checks

| Check | Error |
|---|---|
| the person is employed on that day | 400 |
| an assignment to the project covers the day, and the project is active | 400 |
| the day is not in the future | 400 |
| the month of that day is `Draft` or `Returned`, or does not exist yet | 409 |
| all projects of one day together, after the save, are at most 24 hours | 400, with the total |
| the cell was not changed elsewhere since the page read it | 409, with the current number |

### Why the months are locked

Sending a month and saving hours in it at the same moment would otherwise race: the hours could land in a month that was
just sent. Both take the same lock, so one waits for the other. The 24-hour rule also reads all projects of a day, so the
lock keeps two tabs from each adding 16 hours to different projects of the same day.

## Only for yourself

| Level | How |
|---|---|
| API | the address has no employee; `@user_id` comes from the session and is added to the call by `DbSession` |
| Procedure | `app.week_save` has `@user_id` and no other employee parameter: every row it inserts, changes or deletes is matched on `employee_id = @user_id` |
| Database rights | the API's login has no rights to `app_data.hours`; the only way to write hours is this procedure |

There is no Row-Level Security; why, and what the API must guarantee instead, is in [sql/access.md](sql/access.md).

## Sending a month

- The month has to have more than zero hours in total.
- It can be sent on its last day or later.
- There is no check for "every working day filled": the system does not know plans or days off.

Sending changes the status of the month row. From then on no hours of that month can change, because every save
locks and checks the same row.

## Deciding

1. The supervisor opens the month. The page remembers its version.
2. **Approve** or **Return** is sent with that version.
3. The procedure locks the month and checks: it is `Submitted`, the version is the same, the person deciding is the
   **current** supervisor or an owner for people without one, and it is not their own month.
4. The status and the comment are written in one transaction.

| Situation | What happens |
|---|---|
| The employee took the month back a moment before | 409, the supervisor sees the current state |
| The employee got a new supervisor after sending | the new one decides, the old one no longer sees the month |
| The month comes back after a return | the supervisor sees the cells changed since the return, marked by their `changed at` |
| Several months are approved from the list (`POST /api/months/approve`, up to 100) | each on its own, in a transaction of its own: correct ones are approved, the others are listed with the reason |

## Metrics

Saves, cells added, changed and removed per save, saves with no change, conflicts, months by status, months waiting for a decision and the
age of the oldest, duration of a save, refusals by reason. Without names, projects or ids of people in labels.

In the meter `Punchcard.Api` (`Telemetry/PunchcardMetrics.cs`), exported by OpenTelemetry:

| Metric | What | Labels |
|---|---|---|
| `punchcard.hours.saves` | saves of a week | `changed`: true, or false for a save with no change |
| `punchcard.hours.cells` | cells of a save, from the MERGE of `app.hours_week_save` | `change`: added, changed, removed |
| `punchcard.refusals` | refused requests; 519xx are the conflicts | `number` of the first problem |
| `punchcard.months` | months now (counted every `Metrics__MonthsInterval`, one minute) | `status`; `submitted` wait for a decision |
| `punchcard.months.oldest_waiting` | seconds since the oldest month waiting was sent | |
| `punchcard.procedure.duration` | time of a procedure call, a save among them | `procedure`, `result` |

## Tests

On a real Azure SQL Database container, connected as the application user:

1. Type, change, clear: each `MERGE` branch does what the table says, and the hours of the day, the week and the project
   are right after each.
2. **Saving the same week twice** writes nothing the second time.
3. **Two saves based on the same row version**, and two saves of the same new cell: one succeeds, the other gets 409.
4. More than 24 hours a day across projects is refused, also from two tabs at the same moment.
5. **A cell twice in one request** is refused as a problem of the request, never as error 8672.
6. **A supervisor, a manager and an owner save a week: only their own rows change**, and the API login on the table gets error 229.
7. Without `@user_id` the procedure refuses with 50001.
8. A day outside the assignment, in the future, on a closed project, in a sent month: refused with the right reason and cell.
9. One bad cell in a save of ten: nothing is written, all problems come back.
10. Shortening an assignment past a day with hours is refused; past a day changed to zero it is allowed.
11. Sending and saving at the same moment: either the hours are in the sent month or the save is refused, never lost.
12. Own month, former supervisor, outdated version: the decision is refused.
